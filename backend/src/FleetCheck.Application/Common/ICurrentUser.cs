namespace FleetCheck.Application.Common;

/// <summary>The signed-in user of the current request, if any. Implemented in Api from the token.</summary>
public interface ICurrentUser
{
    /// <summary>The user's ID, or null when nobody is signed in (anonymous request, start-up, migrations).</summary>
    Guid? UserId { get; }
}
