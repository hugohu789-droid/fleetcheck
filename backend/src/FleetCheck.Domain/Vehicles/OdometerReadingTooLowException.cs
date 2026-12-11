namespace FleetCheck.Domain.Vehicles;

/// <summary>FR-V3a: a reading lower than the vehicle's latest one is refused. Returned as 400 on the reading.</summary>
public sealed class OdometerReadingTooLowException(int latestReadingKm)
    : Exception($"A reading cannot be lower than the latest one, {latestReadingKm:N0} km.")
{
    public int LatestReadingKm { get; } = latestReadingKm;
}
