using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Vehicles;

/// <summary>An odometer reading of a vehicle (specs/vehicles.md, Demo v1), at the moment the server took it.</summary>
public sealed class OdometerReading : Entity, ITenantOwned
{
    public const int MaxReadingKm = 2_000_000;

    /// <param name="recordedAt">When it was taken, from the server's clock (an event time, UTC).</param>
    /// <exception cref="ArgumentException">The reading is outside 0 to 2,000,000 km, or the time is not UTC.</exception>
    public OdometerReading(Guid vehicleId, int readingKm, DateTimeOffset recordedAt, OdometerSource source)
    {
        VehicleId = vehicleId;
        ReadingKm = readingKm is >= 0 and <= MaxReadingKm
            ? readingKm
            : throw new ArgumentOutOfRangeException(nameof(readingKm), "A reading is 0 to 2,000,000 km.");
        RecordedAt = recordedAt.Offset == TimeSpan.Zero
            ? recordedAt
            : throw new ArgumentException("An event time is stored in UTC.", nameof(recordedAt));
        Source = source;
    }

    // For EF Core, which sets the stored values.
    private OdometerReading()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    public int ReadingKm { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public OdometerSource Source { get; private set; }
}
