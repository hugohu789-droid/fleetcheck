namespace FleetCheck.Application.Common;

/// <summary>Who did something: a user's name, and nothing else about them.</summary>
public sealed record PersonResponse(Guid Id, string DisplayName);
