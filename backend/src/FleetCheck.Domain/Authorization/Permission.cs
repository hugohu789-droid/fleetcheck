using System.Diagnostics.CodeAnalysis;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>A permission code such as <c>vehicle:write</c> (SPEC 3.2); each is an authorization policy of the same name.</summary>
// The name matches its table (SPEC 8.1). CA1711 reserves the suffix for .NET's old code access
// security permission types, which this is not.
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Named after the SPEC 8.1 table; not a .NET security permission type.")]
public sealed class Permission : Entity
{
    public Permission(string code, string description)
    {
        Code = code;
        Description = description;
    }

    public string Code { get; private set; }

    public string Description { get; private set; }
}
