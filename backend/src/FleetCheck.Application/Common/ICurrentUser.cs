using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Common;

/// <summary>The signed-in user of the current request, if any. Implemented in Api from the token.</summary>
public interface ICurrentUser
{
    /// <summary>The user's ID, or null when nobody is signed in (anonymous request, start-up, migrations).</summary>
    Guid? UserId { get; }

    /// <summary>
    /// Which table the signed-in user is in, or null when nobody is signed in. From the token alone, never from a
    /// tenant scope: a Super Admin acting inside an organisation's scope is still a platform user.
    /// </summary>
    ActorKind? Kind { get; }

    /// <summary>Whether the signed-in user's token grants this permission code (SPEC 3.2).</summary>
    bool Holds(string permission);
}
