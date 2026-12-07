using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_token");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId);

        // Composite: the token's organisation must be its user's (SPEC 7.1 rule 3, see AppUserConfiguration).
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(t => new { t.TenantId, t.AppUserId })
            .HasPrincipalKey(u => new { u.TenantId, u.Id });
        builder.Property(t => t.TokenHash).IsRequired().IsAuditHidden();

        // Nullable: null while the token is usable; set when it is rotated, logged out or revoked.
        builder.Property(t => t.RevokedAt);

        // Nullable only so the previous version, which does not set it, keeps working during the deploy
        // (docs/database.md, expand first). Every token this version writes has it; for a token without it,
        // rotation takes the start from the rest of its family (RefreshTokens.FamilyStartFromSiblingsAsync).
        builder.Property(t => t.FamilyStartedAt);

        // Refresh finds a token by its hash before the organisation is known, so this index does not start
        // with tenant_id: the one exception on this table (docs/database.md, refresh token hash).
        builder.HasIndex(t => t.TokenHash).IsUnique();

        // A user's tokens (revoked together when the account is disabled), and a family's (reuse detection).
        builder.HasIndex(t => new { t.TenantId, t.AppUserId });
        builder.HasIndex(t => new { t.TenantId, t.FamilyId });
    }
}

internal sealed class PlatformRefreshTokenConfiguration : IEntityTypeConfiguration<PlatformRefreshToken>
{
    public void Configure(EntityTypeBuilder<PlatformRefreshToken> builder)
    {
        builder.ToTable("platform_refresh_token");
        builder.HasOne<PlatformUser>().WithMany().HasForeignKey(t => t.PlatformUserId);
        builder.Property(t => t.TokenHash).IsRequired().IsAuditHidden();

        // Nullable: null while the token is usable; set when it is rotated, logged out or revoked.
        builder.Property(t => t.RevokedAt);

        // Nullable only so the previous version, which does not set it, keeps working during the deploy
        // (docs/database.md, expand first). Every token this version writes has it; for a token without it,
        // rotation takes the start from the rest of its family (RefreshTokens.FamilyStartFromSiblingsAsync).
        builder.Property(t => t.FamilyStartedAt);

        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.PlatformUserId);
        builder.HasIndex(t => t.FamilyId);
    }
}
