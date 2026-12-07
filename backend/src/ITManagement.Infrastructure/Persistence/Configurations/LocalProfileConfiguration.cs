using ITManagement.Domain.Common;
using ITManagement.Domain.Entities.Asset;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>local_profiles</c>.</summary>
public sealed class LocalProfileConfiguration : IEntityTypeConfiguration<LocalProfile>
{
    public void Configure(EntityTypeBuilder<LocalProfile> b)
    {
        b.ToTable("local_profiles", t => t.HasCheckConstraint("CK_Profile_Counts", "\"MaxFiles\" >= 0 AND \"UsedFiles\" >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.StorageBackend).HasMaxLength(16).HasDefaultValue(StorageBackends.Agent);
        b.HasIndex(x => new { x.UserId, x.AssetId, x.StorageBackend }).IsUnique();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}
