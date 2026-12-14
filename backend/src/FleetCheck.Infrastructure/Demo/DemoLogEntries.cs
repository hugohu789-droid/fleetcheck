using FleetCheck.Application.Demo;
using FleetCheck.Domain.LogEntries;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>
/// A few costs and services of the demo vehicles (specs/demo-data.md, Data), so the Costs and Maintenance pages have
/// something to add up before a visitor writes anything. Dates are counted back from the day of the seed; suppliers and
/// amounts are made up, and GST is left out, since it is only ever copied from a receipt.
/// </summary>
internal static class DemoLogEntries
{
    public static IEnumerable<LogEntry> For(string organisation, DateOnly today, IReadOnlyDictionary<string, Guid> vehicleIds)
    {
        LogEntry Fuel(string plate, int daysAgo, decimal amount, decimal litres, int km) =>
            new(vehicleIds[plate], LogEntryType.Fuel, new LogEntryDetails(today.AddDays(-daysAgo), amount, Supplier: "Sample Fuel Stop", OdometerKm: km, Litres: litres, IsFullTank: true), "NZD");
        LogEntry Service(string plate, int daysAgo, decimal amount, int km, string description, int nextKm) =>
            new(vehicleIds[plate], LogEntryType.Service, new LogEntryDetails(today.AddDays(-daysAgo), amount, Supplier: "Sample Garage", OdometerKm: km, Description: description, NextServiceKm: nextKm), "NZD");

        return organisation switch
        {
            DemoAccounts.OrganisationA =>
            [
                Fuel("KFT101", 6, 412.60m, 218.4m, 410_900),
                Fuel("KFT202", 11, 128.35m, 66.2m, 94_120),
                Fuel("KFT215", 15, 141.90m, 73.1m, 168_020),
                Service("KFT202", 48, 389.00m, 92_300, "Oil and filter, brakes checked", 107_300),
            ],
            DemoAccounts.OrganisationB =>
            [
                Fuel("HBR520", 8, 155.20m, 79.8m, 148_100),
                Service("HBR410", 33, 265.00m, 58_700, "Oil and filter, tyres rotated", 73_700),
            ],
            _ => [],
        };
    }
}
