using Chiya.Api.Models;
using Chiya.Api.Models.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Chiya.Api.Data;

public class ChiyaDbContext(DbContextOptions<ChiyaDbContext> options)
    : IdentityUserContext<ApplicationUser, Guid>(options)
{
    /// <summary>
    /// Domain user profile row. Named "Profiles" (not "Users") because
    /// <see cref="IdentityUserContext{TUser,TKey}"/> already declares a
    /// <c>DbSet&lt;ApplicationUser&gt; Users</c> — the physical table is still "Users".
    /// </summary>
    public DbSet<User> Profiles => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ReviewTag> ReviewTags => Set<ReviewTag>();
    public DbSet<PlaceCuisineTag> PlaceCuisineTags => Set<PlaceCuisineTag>();
    public DbSet<FoodList> FoodLists => Set<FoodList>();
    public DbSet<Follow> Follows => Set<Follow>();
    public DbSet<Like> Likes => Set<Like>();
    public DbSet<PlaceSubmission> PlaceSubmissions => Set<PlaceSubmission>();
    public DbSet<Report> Reports => Set<Report>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.FollowerCount).HasDefaultValue(0);
            e.Property(u => u.FollowingCount).HasDefaultValue(0);
        });

        modelBuilder.Entity<ApplicationUser>(e =>
        {
            e.HasIndex(a => a.DomainUserId).IsUnique();
            e.HasOne(a => a.DomainUser).WithOne()
                .HasForeignKey<ApplicationUser>(a => a.DomainUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.Property(t => t.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(t => t.ApplicationUser).WithMany().HasForeignKey(t => t.ApplicationUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Place>(e =>
        {
            e.Property(p => p.Geom).HasColumnType("geometry (point, 4326)");
            e.Property(p => p.Source).HasConversion<string>();
            e.Property(p => p.Category).HasConversion<string>();
            e.Property(p => p.PriceRange).HasConversion<string>();
            e.Property(p => p.Status).HasConversion<string>();
            e.Property(p => p.AggregateRating).HasColumnType("numeric(2,1)").HasDefaultValue(0m);
            e.Property(p => p.TotalReviews).HasDefaultValue(0);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("now()");
            e.Property(p => p.UpdatedAt).HasDefaultValueSql("now()");
            e.HasIndex(p => p.Geom).HasMethod("GIST");
            e.HasIndex(p => p.ExternalId);
            e.HasOne(p => p.Submitter).WithMany().HasForeignKey(p => p.SubmittedBy).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Review>(e =>
        {
            e.Property(r => r.Rating).HasColumnType("numeric(2,1)");
            e.Property(r => r.TotalLikes).HasDefaultValue(0);
            e.Property(r => r.TotalComments).HasDefaultValue(0);
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");
            e.Property(r => r.UpdatedAt).HasDefaultValueSql("now()");
            e.HasOne(r => r.CreatedBy).WithMany(u => u.Reviews).HasForeignKey(r => r.CreatedById);
            e.HasOne(r => r.Place).WithMany(p => p.Reviews).HasForeignKey(r => r.PlaceId);
        });

        modelBuilder.Entity<Comment>(e =>
        {
            e.Property(c => c.TotalLikes).HasDefaultValue(0);
            e.Property(c => c.CreatedAt).HasDefaultValueSql("now()");
            e.Property(c => c.UpdatedAt).HasDefaultValueSql("now()");
            e.HasIndex(c => c.ReviewId);
            e.HasOne(c => c.Review).WithMany(r => r.Comments).HasForeignKey(c => c.ReviewId);
            e.HasOne(c => c.CreatedBy).WithMany().HasForeignKey(c => c.CreatedById);
        });

        modelBuilder.Entity<Tag>(e =>
        {
            e.Property(t => t.Category).HasConversion<string>();
            e.Property(t => t.AppliesTo).HasConversion<string>();
            e.HasIndex(t => t.Label).IsUnique();
        });

        modelBuilder.Entity<ReviewTag>(e =>
        {
            e.HasKey(rt => new { rt.ReviewId, rt.TagId });
            e.HasOne(rt => rt.Review).WithMany(r => r.Tags).HasForeignKey(rt => rt.ReviewId);
            e.HasOne(rt => rt.Tag).WithMany(t => t.ReviewTags).HasForeignKey(rt => rt.TagId);
        });

        modelBuilder.Entity<PlaceCuisineTag>(e =>
        {
            e.HasKey(pt => new { pt.PlaceId, pt.TagId });
            e.HasOne(pt => pt.Place).WithMany(p => p.CuisineTags).HasForeignKey(pt => pt.PlaceId);
            e.HasOne(pt => pt.Tag).WithMany(t => t.PlaceTags).HasForeignKey(pt => pt.TagId);
        });

        modelBuilder.Entity<FoodList>(e =>
        {
            e.Property(l => l.IsPublic).HasDefaultValue(true);
            e.Property(l => l.TotalLikes).HasDefaultValue(0);
            e.Property(l => l.CreatedAt).HasDefaultValueSql("now()");
            e.Property(l => l.UpdatedAt).HasDefaultValueSql("now()");
            e.HasOne(l => l.CreatedBy).WithMany(u => u.FoodLists).HasForeignKey(l => l.CreatedById);
        });

        modelBuilder.Entity<Follow>(e =>
        {
            e.HasIndex(f => new { f.FollowerId, f.FollowingId }).IsUnique();
            e.Property(f => f.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(f => f.Follower).WithMany().HasForeignKey(f => f.FollowerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.Following).WithMany().HasForeignKey(f => f.FollowingId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Like>(e =>
        {
            e.Property(l => l.TargetType).HasConversion<string>();
            e.Property(l => l.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(l => new { l.UserId, l.TargetType, l.TargetId }).IsUnique();
            e.HasIndex(l => new { l.TargetType, l.TargetId });
            e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId);
        });

        modelBuilder.Entity<PlaceSubmission>(e =>
        {
            e.Property(s => s.Status).HasConversion<string>();
            e.Property(s => s.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(s => s.Place).WithMany().HasForeignKey(s => s.PlaceId);
            e.HasOne(s => s.SubmittedBy).WithMany().HasForeignKey(s => s.SubmittedById);
            e.HasOne(s => s.ReviewedBy).WithMany().HasForeignKey(s => s.ReviewedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Report>(e =>
        {
            e.Property(r => r.TargetType).HasConversion<string>();
            e.Property(r => r.Reason).HasConversion<string>();
            e.Property(r => r.Status).HasConversion<string>();
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(r => r.Status);
            e.HasOne(r => r.ReportedBy).WithMany().HasForeignKey(r => r.ReportedById);
        });
    }
}
