namespace FleetCheck.Api.Jobs;

/// <summary>Background jobs (section <c>Jobs</c>).</summary>
public sealed class JobOptions
{
    public const string Section = "Jobs";

    /// <summary>
    /// Whether background jobs run. On by default; the integration tests switch them off unless a test is
    /// about a job, so a job cannot change a test's rows underneath it.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
