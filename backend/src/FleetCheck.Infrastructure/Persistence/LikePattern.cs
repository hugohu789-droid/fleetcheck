namespace FleetCheck.Infrastructure.Persistence;

/// <summary>A search text as an ILIKE pattern, matched as typed: LIKE's own characters in it are not wildcards.</summary>
internal static class LikePattern
{
    public const string Escape = "\\";

    public static string Containing(string text)
    {
        var escaped = text.Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        return $"%{escaped}%";
    }
}
