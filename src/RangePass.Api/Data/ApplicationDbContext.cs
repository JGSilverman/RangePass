using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace RangePass.Api.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<UserFirearm> UserFirearms => Set<UserFirearm>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<UserFirearm>(firearm =>
        {
            firearm.ToTable("UserFirearms");
            firearm.HasKey(f => f.Id);

            firearm.Property(f => f.UserId).IsRequired();
            firearm.Property(f => f.Make).IsRequired().HasMaxLength(UserFirearm.MakeMaxLength);
            firearm.Property(f => f.Model).IsRequired().HasMaxLength(UserFirearm.ModelMaxLength);
            firearm.Property(f => f.SerialNumber).HasMaxLength(UserFirearm.SerialNumberMaxLength);
            firearm.Property(f => f.Nickname).HasMaxLength(UserFirearm.NicknameMaxLength);
            firearm.Property(f => f.CreatedAtUtc).IsRequired();
            firearm.Property(f => f.UpdatedAtUtc).IsRequired();

            // Deleting an account deletes its firearms.
            firearm.HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            firearm.HasIndex(f => f.UserId);
        });
    }
}
