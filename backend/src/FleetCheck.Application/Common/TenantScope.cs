namespace FleetCheck.Application.Common;

/// <summary>
/// An explicit tenant for code that runs outside a web request: background jobs, the daily
/// recalculation, imports and the telematics processor (SPEC 7.1 rule 4, CLAUDE.md). Also for the Super Admin's
/// platform endpoints, for the organisation in their route (SPEC 7.1 rule 1, exception):
/// <code>
/// using (TenantScope.For(tenantId))
/// {
///     await recalculate.RunAsync(cancellationToken);
/// }
/// </code>
/// </summary>
/// <remarks>
/// Held in an <see cref="AsyncLocal{T}"/>, so it flows into awaited calls and tasks started inside the
/// <c>using</c> block, and is not seen by code running at the same time for another tenant.
/// Disposing restores the tenant that was current before, so scopes can be nested.
/// </remarks>
public static class TenantScope
{
    private static readonly AsyncLocal<Guid?> _current = new();

    /// <summary>The tenant of the innermost open scope, or null outside any scope.</summary>
    public static Guid? Current => _current.Value;

    /// <summary>Makes <paramref name="tenantId"/> the current tenant until the result is disposed.</summary>
    public static IDisposable For(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A tenant scope needs a tenant ID.", nameof(tenantId));
        }

        var previous = _current.Value;
        _current.Value = tenantId;
        return new Restore(previous);
    }

    private sealed class Restore(Guid? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _current.Value = previous;
        }
    }
}
