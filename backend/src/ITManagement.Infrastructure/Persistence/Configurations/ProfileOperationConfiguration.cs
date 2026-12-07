using ITManagement.Domain.Entities.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>profile_operations</c> (ràng buộc idempotency và tối đa 1 lệnh đang chờ/hồ sơ).</summary>
public sealed class ProfileOperationConfiguration : IEntityTypeConfiguration<ProfileOperation>
{
    public void Configure(EntityTypeBuilder<ProfileOperation> b)
    {
        b.ToTable("profile_operations");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.ProfileId, x.RequestId }).IsUnique();
        b.HasIndex(x => x.ProfileId).IsUnique().HasFilter("\"CompletedAt\" IS NULL");
        b.Property(x => x.State).HasMaxLength(24);
        b.Property(x => x.Kind).HasMaxLength(24);
        b.Property(x => x.FileName).HasMaxLength(512);
        b.Property(x => x.RequestHash).HasMaxLength(64);
        b.Property(x => x.ErrorCode).HasMaxLength(64);
        b.HasOne<LocalProfile>().WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}
