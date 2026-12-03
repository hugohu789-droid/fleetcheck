using System.Security.Claims;
using FleetCheck.Application.Common;

namespace FleetCheck.Api;

/// <summary>Reads the signed-in user's ID from the request's token claims.</summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;
}
