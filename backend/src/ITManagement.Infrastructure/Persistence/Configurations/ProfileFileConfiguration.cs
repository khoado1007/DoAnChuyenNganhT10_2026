using ITManagement.Domain.Entities.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>profile_files</c>.</summary>
public sealed class ProfileFileConfiguration : IEntityTypeConfiguration<ProfileFile>
{
    public void Configure(EntityTypeBuilder<ProfileFile> b)
    {
        b.ToTable("profile_files");
        b.HasKey(x => x.Id);
        b.Property(x => x.StorageKey).HasMaxLength(64);
        b.Property(x => x.Name).HasMaxLength(512);
        b.Property(x => x.Folder).HasMaxLength(16);
        b.Property(x => x.Extension).HasMaxLength(32);
        b.Property(x => x.Encrypted).HasDefaultValue(false);
        b.HasIndex(x => new { x.ProfileId, x.Folder, x.Name }).IsUnique();
        b.HasOne<LocalProfile>().WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}
