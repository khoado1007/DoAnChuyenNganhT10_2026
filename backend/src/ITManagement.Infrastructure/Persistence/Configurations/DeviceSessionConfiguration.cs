using ITManagement.Domain.Entities.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>device_sessions</c> (mỗi máy chỉ có tối đa 1 phiên đang mở).</summary>
public sealed class DeviceSessionConfiguration : IEntityTypeConfiguration<DeviceSession>
{
    public void Configure(EntityTypeBuilder<DeviceSession> b)
    {
        b.ToTable("device_sessions");
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.AssetId).IsUnique().HasFilter("\"EndedAt\" IS NULL");
        b.HasOne<LocalProfile>().WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}
