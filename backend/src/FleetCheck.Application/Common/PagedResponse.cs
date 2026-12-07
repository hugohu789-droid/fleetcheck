namespace FleetCheck.Application.Common;

/// <summary>One page of a list (docs/backend.md, lists are paged).</summary>
/// <param name="Total">How many items the whole list has, not this page.</param>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
