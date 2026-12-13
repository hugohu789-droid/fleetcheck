namespace FleetCheck.Application.Vehicles;

/// <summary>The query of <c>GET /api/vehicles</c> (specs/vehicles.md, Demo v1, part 1).</summary>
public sealed record ListVehiclesRequest
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    public const int SearchMaxLength = 100;

    /// <summary>The sort fields; <c>-field</c> sorts descending.</summary>
    public static IReadOnlyList<string> SortFields { get; } = ["plate", "nextDueDate", "complianceStatus"];

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Vehicles per page, 1 to 100.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>Part of the plate, make or model, without regard to case.</summary>
    public string? Search { get; init; }

    /// <summary><c>in_service</c>, <c>off_road</c> or <c>archived</c>. Archived vehicles are listed only when asked for.</summary>
    public string? OperationalStatus { get; init; }

    /// <summary><c>ok</c>, <c>due_soon</c>, <c>overdue</c> or <c>unknown</c>.</summary>
    public string? ComplianceStatus { get; init; }

    /// <summary><c>true</c>: only vehicles that are not road legal (FR-V7).</summary>
    public bool? NotRoadLegal { get; init; }

    /// <summary><c>true</c>: only vehicles assigned now to the driver linked to the signed-in user (FR-V4).</summary>
    public bool? AssignedToMe { get; init; }

    /// <summary><c>plate</c>, <c>nextDueDate</c> or <c>complianceStatus</c>, each with a leading <c>-</c> for descending.</summary>
    public string Sort { get; init; } = "plate";
}
