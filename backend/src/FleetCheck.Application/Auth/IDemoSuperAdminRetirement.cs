namespace FleetCheck.Application.Auth;

/// <summary>
/// Disables the old public Super Admin, <c>superadmin@demo.fleetcheck.test</c>, and revokes its refresh tokens, once
/// another active Super Admin exists (SPEC FR-A4). Run at every start; nothing is deleted. Implemented in
/// Infrastructure.
/// </summary>
public interface IDemoSuperAdminRetirement
{
    Task RetireAsync(CancellationToken cancellationToken);
}
