using System.Threading.RateLimiting;

namespace FleetCheck.Api.Auth;

/// <summary>What a rate limiter decided for one request.</summary>
/// <param name="RetryAfter">For a refusal: what the limiter said to wait, if it said.</param>
/// <param name="IsFirstRefusalInWindow">
/// For a refusal: the first for its key in this window, the only one the security log records (SPEC FR-L2).
/// </param>
public readonly record struct RateLimitDecision(bool IsAllowed, TimeSpan? RetryAfter, bool IsFirstRefusalInWindow)
{
    public static RateLimitDecision Allowed => new(true, null, false);

    /// <summary>The refused key, to take its mark back (<see cref="RateLimitRefusals.NotRecorded"/>). Internal, so no log prints it: it may hold an email.</summary>
    internal string? RefusedKey { get; private init; }

    /// <summary>The refusal a lease from the limiter says, and whether it is the first of its window.</summary>
    internal static RateLimitDecision Refused(RateLimitLease lease, RateLimitRefusals refusals, string key) =>
        new(false, lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : null, refusals.Refused(key)) { RefusedKey = key };
}

/// <summary>
/// Which rate-limit keys already had a refusal recorded in their current window, so the security log gets one row
/// per key and window (SPEC FR-L2: of one limit's refusals for one key in one window, only the first is recorded).
/// Kept in memory beside the limiter, per API instance, as the limits are.
/// </summary>
/// <remarks>
/// A key is marked at its first refusal, and the mark is cleared on each permit its limiter grants. In a fixed
/// window a refusal comes only once every permit of that window is granted, so the first refusal of each window
/// finds no mark. Not thread-safe: the limiter calls it under the same lock as its own decision, so no grant or
/// refusal of another request falls between the two at a window boundary. Holds email addresses as part of keys,
/// in memory only; no row stores them.
/// </remarks>
internal sealed class RateLimitRefusals(TimeSpan window, TimeProvider time)
{
    private readonly Dictionary<string, long> _marked = new(StringComparer.Ordinal);
    private long _lastSweep = time.GetTimestamp();

    public void Granted(string key) => _marked.Remove(key);

    /// <summary>Marks the key; true when it was not marked, so this refusal is the window's first.</summary>
    public bool Refused(string key)
    {
        var now = time.GetTimestamp();
        Sweep(now);
        return _marked.TryAdd(key, now);
    }

    /// <summary>
    /// Takes the mark back when the row of the window's first refusal could not be saved, so the next refusal is
    /// recorded instead. (If a new window's first refusal came in between, it may get a second row: better than none.)
    /// </summary>
    public void NotRecorded(string key) => _marked.Remove(key);

    // A key whose refusals stop keeps its mark until its next grant. Marks older than two windows are dropped: a
    // refusal that late is in a later window, which began with grants that would have cleared the mark anyway. Two,
    // not one, because the limiter replenishes on a timer, so a window can run a little longer than its length.
    private void Sweep(long now)
    {
        var stale = window * 2;
        if (time.GetElapsedTime(_lastSweep, now) < stale)
        {
            return;
        }

        _lastSweep = now;
        foreach (var key in _marked.Where(m => time.GetElapsedTime(m.Value, now) >= stale).Select(m => m.Key).ToList())
        {
            _marked.Remove(key);
        }
    }
}
