using AwsCostRootCause.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AwsCostRootCause.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<RootCause> RootCauses => Set<RootCause>();
    public DbSet<RemediationRequest> RemediationRequests => Set<RemediationRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<RootCause>()
            .HasIndex(r => r.CreatedAt);
    }
}
