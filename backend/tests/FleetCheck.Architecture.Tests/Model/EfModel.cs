using FleetCheck.Application.Common;
using FleetCheck.Infrastructure;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace FleetCheck.Architecture.Tests.Model;

/// <summary>
/// The EF Core model as the app builds it (same registration, AddInfrastructure), read without a
/// database. The design-time model keeps every detail migrations use: column types, index names,
/// delete behaviours.
/// </summary>
internal static class EfModel
{
    private static readonly Lazy<IModel> _model = new(Load);

    public static IModel Current => _model.Value;

    public static IEnumerable<IEntityType> EntityTypes => Current.GetEntityTypes();

    /// <summary>Table and column, e.g. <c>tenant.name</c>, for messages and allow-lists.</summary>
    public static string ColumnName(IProperty property)
    {
        // GetTableName()!: every entity in this model is mapped to a table (no views, no owned-only types).
        var table = StoreObjectIdentifier.Table(property.DeclaringType.GetTableName()!, property.DeclaringType.GetSchema());
        return $"{table.Name}.{property.GetColumnName(table)}";
    }

    private static IModel Load()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new EmptyConfiguration());
        services.AddScoped<ICurrentUser, NoUser>();
        services.AddScoped<ICurrentTenant, NoTenant>();
        services.AddInfrastructure();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        return db.GetService<IDesignTimeModel>().Model;
    }

    private sealed class NoUser : ICurrentUser
    {
        public Guid? UserId => null;

        public Domain.Logs.ActorKind? Kind => null;

        public bool Holds(string permission) => false;
    }

    private sealed class NoTenant : ICurrentTenant
    {
        public Guid? TenantId => null;
    }

    // No connection string: the model is built without connecting to a database.
    private sealed class EmptyConfiguration : IConfiguration
    {
        public string? this[string key] { get => null; set { } }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);

        public IConfigurationSection GetSection(string key) => new EmptySection(key);

        private sealed class EmptySection(string key) : IConfigurationSection
        {
            public string? this[string k] { get => null; set { } }

            public string Key => key;

            public string Path => key;

            public string? Value { get => null; set { } }

            public IEnumerable<IConfigurationSection> GetChildren() => [];

            public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);

            public IConfigurationSection GetSection(string k) => new EmptySection(k);
        }
    }
}
