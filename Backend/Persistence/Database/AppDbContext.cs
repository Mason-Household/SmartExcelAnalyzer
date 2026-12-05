using Domain.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Persistence.Database;

/// <summary>
/// Postgres: who owns which document. Schema changes are EF Core migrations
/// (Persistence/Migrations), applied at startup.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OwnedDocument> Documents => Set<OwnedDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var document = modelBuilder.Entity<OwnedDocument>();
        document.ToTable("documents");
        document.HasKey(d => d.Id);
        document.Property(d => d.Id).HasColumnName("id");
        document.Property(d => d.UserId).HasColumnName("user_id").HasMaxLength(256).IsRequired();
        document.Property(d => d.FileName).HasColumnName("file_name").HasMaxLength(512).IsRequired();
        document.Property(d => d.RowCount).HasColumnName("row_count");
        document.Property(d => d.CreatedAt).HasColumnName("created_at");
        // Every lookup is "this user's documents", newest first.
        document.HasIndex(d => new { d.UserId, d.CreatedAt });
    }
}

/// <summary>Lets `dotnet ef migrations add` build the context without starting the API.</summary>
public class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=smartexcel;Username=smartexcel;Password=design-time-only")
            .Options);
}
