using ITManagement.Domain.Entities.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>profile_file_blobs</c> lưu nội dung tệp mô phỏng dạng <c>bytea</c>.</summary>
public sealed class ProfileFileBlobConfiguration : IEntityTypeConfiguration<ProfileFileBlob>
{
    public void Configure(EntityTypeBuilder<ProfileFileBlob> b)
    {
        b.ToTable("profile_file_blobs");
        b.HasKey(x => x.StorageKey);
        b.Property(x => x.StorageKey).HasMaxLength(64);
        b.Property(x => x.Content).IsRequired();
        b.HasIndex(x => new { x.AssetId, x.UserId, x.ProfileId });
        b.HasOne<LocalProfile>()
            .WithMany()
            .HasForeignKey(x => x.ProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
