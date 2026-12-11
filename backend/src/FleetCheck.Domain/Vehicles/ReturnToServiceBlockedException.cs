namespace FleetCheck.Domain.Vehicles;

/// <summary>
/// FR-V9: a vehicle cannot be moved to <c>in_service</c> while it is not road legal (FR-V7). Returned as 400 on the
/// operational status.
/// </summary>
public sealed class ReturnToServiceBlockedException()
    : Exception("This vehicle cannot return to service while a registration, WoF or CoF is overdue.");
