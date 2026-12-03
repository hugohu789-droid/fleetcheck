namespace FleetCheck.Domain.Users;

/// <summary>What organisation users and platform users (Super Admins) have in common: a sign-in.</summary>
public interface IUserAccount
{
    string Email { get; }

    string DisplayName { get; }

    string PasswordHash { get; }

    UserStatus Status { get; }
}
