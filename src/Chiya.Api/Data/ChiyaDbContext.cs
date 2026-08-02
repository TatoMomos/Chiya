using Chiya.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Data;

public class ChiyaDbContext(DbContextOptions<ChiyaDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<FoodList> FoodLists => Set<FoodList>();
    public DbSet<ListPlace> ListPlaces => Set<ListPlace>();
    public DbSet<Follow> Follows => Set<Follow>();
    public DbSet<Like> Likes => Set<Like>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.CreatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<Place>(e =>
        {
            e.Property(p => p.Geom).HasColumnType("geometry (point, 4326)");
            e.Property(p => p.Source).HasConversion<string>();
            e.HasIndex(p => p.Geom).HasMethod("GIST");
        });

        modelBuilder.Entity<Review>(e =>
        {
            e.Property(r => r.Rating).HasColumnType("numeric(2,1)");
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(r => r.User).WithMany(u => u.Reviews).HasForeignKey(r => r.UserId);
            e.HasOne(r => r.Place).WithMany(p => p.Reviews).HasForeignKey(r => r.PlaceId);
        });

        modelBuilder.Entity<FoodList>(e =>
        {
            e.HasOne(l => l.User).WithMany(u => u.FoodLists).HasForeignKey(l => l.UserId);
        });

        modelBuilder.Entity<ListPlace>(e =>
        {
            e.HasKey(lp => new { lp.ListId, lp.PlaceId });
            e.Property(lp => lp.AddedAt).HasDefaultValueSql("now()");
            e.HasOne(lp => lp.List).WithMany(l => l.ListPlaces).HasForeignKey(lp => lp.ListId);
            e.HasOne(lp => lp.Place).WithMany(p => p.ListPlaces).HasForeignKey(lp => lp.PlaceId);
        });

        modelBuilder.Entity<Follow>(e =>
        {
            e.HasKey(f => new { f.FollowerId, f.FollowedId });
            e.HasOne(f => f.Follower).WithMany().HasForeignKey(f => f.FollowerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.Followed).WithMany().HasForeignKey(f => f.FollowedId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Like>(e =>
        {
            e.HasKey(l => new { l.UserId, l.ReviewId });
            e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId);
            e.HasOne(l => l.Review).WithMany(r => r.Likes).HasForeignKey(l => l.ReviewId);
        });
    }
}
