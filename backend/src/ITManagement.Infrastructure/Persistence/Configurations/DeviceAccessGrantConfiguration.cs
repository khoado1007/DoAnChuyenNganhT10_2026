using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>device_access_grants</c>.</summary>
public sealed class DeviceAccessGrantConfiguration : IEntityTypeConfiguration<DeviceAccessGrant>
{
    public void Configure(EntityTypeBuilder<DeviceAccessGrant> b)
    {
        b.ToTable("device_access_grants");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.UserId, x.AssetId }).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}
