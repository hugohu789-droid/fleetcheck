namespace FleetCheck.Application.Common;

/// <summary>
/// The caller holds the endpoint's permission but may not use it here: a platform user on an organisation's own data
/// (specs/dashboard.md and specs/todos.md, Demo v1). Returned as 403 problem details.
/// </summary>
public sealed class ForbiddenException(string message) : Exception(message);
