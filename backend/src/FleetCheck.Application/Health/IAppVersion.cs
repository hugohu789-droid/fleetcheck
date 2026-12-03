namespace FleetCheck.Application.Health;

/// <summary>The running API's build version. Implemented in Api, which owns the deployed assembly.</summary>
public interface IAppVersion
{
    string Value { get; }
}
