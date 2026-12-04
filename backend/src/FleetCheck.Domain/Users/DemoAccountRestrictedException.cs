namespace FleetCheck.Domain.Users;

/// <summary>
/// A demo account tried something demo accounts may not do (FR-A4): change its password, or delete an
/// organisation or a user. Their credentials are public, so these would let anyone lock others out of the
/// demo or empty it.
/// </summary>
public sealed class DemoAccountRestrictedException(string message) : Exception(message);
