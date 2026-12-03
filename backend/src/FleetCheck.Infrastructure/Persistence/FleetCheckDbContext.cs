using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>EF Core context for the FleetCheck database. No entities yet; they arrive with I1.</summary>
public sealed class FleetCheckDbContext(DbContextOptions<FleetCheckDbContext> options) : DbContext(options);
