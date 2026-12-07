namespace FleetCheck.Domain.Users;

/// <summary>
/// Something FR-A4 refuses for shared accounts (flagged <c>IsDemo</c>), whose credentials are public: a shared
/// account changing its password or deleting an organisation or a user, or anyone but the Super Admin changing a
/// shared account (a rename by an Org Admin).
/// </summary>
public sealed class DemoAccountRestrictedException(string message) : Exception(message);
