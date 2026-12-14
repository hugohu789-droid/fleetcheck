using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// NetArchTest custom rule that fails a type when one of its method bodies calls a banned method.
/// </summary>
/// <remarks>
/// NetArchTest's built-in rules work at type level: they can say "does not use DateTime" but
/// not "does not call DateTime.Now". This rule reads the compiled IL (through Mono.Cecil, which
/// NetArchTest already uses) and matches the exact method, so `using static`, aliases and
/// comments make no difference and a #pragma cannot switch it off.
/// </remarks>
internal sealed class BannedCallRule : ICustomRule
{
    private static readonly HashSet<Code> _callOpCodes = [Code.Call, Code.Callvirt, Code.Newobj, Code.Ldftn, Code.Ldvirtftn];

    private readonly HashSet<(string DeclaringType, string Method)> _banned;
    private readonly Func<TypeDefinition, bool> _isAllowedOwner;
    // A set, because NetArchTest calls MeetsRule more than once per type (once to decide the
    // result, again to list the failing types), so the same violation is found twice.
    private readonly SortedSet<string> _violations = new(StringComparer.Ordinal);

    /// <param name="banned">Methods to ban, as (declaring type full name, IL method name).
    /// Property getters use their IL name, for example <c>get_Now</c>, constructors <c>.ctor</c>, and a generic type
    /// its name without arguments, for example <c>DbSet`1</c>. All overloads match.</param>
    /// <param name="isAllowedOwner">Optional exception: calls are allowed inside these source types.</param>
    public BannedCallRule(
        IEnumerable<(string DeclaringType, string Method)> banned,
        Func<TypeDefinition, bool>? isAllowedOwner = null)
    {
        _banned = [.. banned];
        _isAllowedOwner = isAllowedOwner ?? (_ => false);
    }

    /// <summary>Each violation as "SourceType.Method calls DeclaringType.Method".</summary>
    public IReadOnlyCollection<string> Violations => _violations;

    public bool MeetsRule(TypeDefinition type)
    {
        var owner = SourceType(type);
        if (_isAllowedOwner(owner))
        {
            return true;
        }

        var meets = true;
        foreach (var method in WithNestedTypes(type).SelectMany(t => t.Methods).Where(m => m.HasBody))
        {
            foreach (var instruction in method.Body.Instructions)
            {
                if (_callOpCodes.Contains(instruction.OpCode.Code)
                    && instruction.Operand is MethodReference called
                    && _banned.Contains((called.DeclaringType.GetElementType().FullName, called.Name)))
                {
                    _violations.Add($"{owner.FullName}.{method.Name} calls {called.DeclaringType.FullName}.{called.Name}");
                    meets = false;
                }
            }
        }

        return meets;
    }

    // NetArchTest does not hand compiler-generated nested types (Foo/<>c for lambdas,
    // Foo/<GetAsync>d__3 for async methods) to a custom rule, so a call inside a lambda would
    // be missed. Scan them here, as part of the type that contains them.
    private static IEnumerable<TypeDefinition> WithNestedTypes(TypeDefinition type)
    {
        yield return type;
        foreach (var nested in type.NestedTypes.SelectMany(WithNestedTypes))
        {
            yield return nested;
        }
    }

    // Lambdas, async methods and iterators compile into nested types such as Foo/<>c or
    // Foo/<GetAsync>d__3. Walk up to the outermost type so a call is judged by the class
    // the developer wrote it in, not by the compiler-generated class that holds it.
    private static TypeDefinition SourceType(TypeDefinition type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }
}
