using FleetCheck.Application.Common;

namespace FleetCheck.Api;

/// <summary>Reads the signed-in user's ID from the access token's <c>sub</c> claim.</summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimNames.Subject)?.Value, out var id)
            ? id
            : null;
}
