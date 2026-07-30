using Microsoft.EntityFrameworkCore;
using iRouteApi.Entities;

namespace iRouteApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ProcessedFile> ProcessedFiles => Set<ProcessedFile>();
    public DbSet<Transaction> Transactions => Set<Transaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ProcessedFile>(entity =>
        {
            entity.HasIndex(e => e.FileName).IsUnique();
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasIndex(e => e.DeduplicationKey);
            entity.HasIndex(e => e.Status);

            entity.HasOne(e => e.ProcessedFile)
                  .WithMany(p => p.Transactions)
                  .HasForeignKey(e => e.ProcessedFileId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
