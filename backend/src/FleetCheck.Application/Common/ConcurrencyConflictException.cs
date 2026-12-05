namespace FleetCheck.Application.Common;

/// <summary>
/// The record was changed by another request between loading and saving (row version, <c>xmin</c>), so the
/// change was not saved. Returned as 409 problem details (docs/backend.md, status codes).
/// </summary>
public sealed class ConcurrencyConflictException(string message) : Exception(message);
