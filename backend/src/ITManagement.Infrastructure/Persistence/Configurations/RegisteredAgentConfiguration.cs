using ITManagement.Domain.Entities.Agents;
using ITManagement.Domain.Entities.Asset;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>agents</c>.</summary>
public sealed class RegisteredAgentConfiguration : IEntityTypeConfiguration<RegisteredAgent>
{
    public void Configure(EntityTypeBuilder<RegisteredAgent> b)
    {
        b.ToTable("agents");
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.AssetId).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
        b.HasIndex(x => x.InstanceId).IsUnique();
        b.HasIndex(x => x.CredentialHash).IsUnique();
        b.Property(x => x.CredentialHash).HasMaxLength(64);
        b.Property(x => x.Mode).HasMaxLength(9);
        b.Property(x => x.Hostname).HasMaxLength(200);
        b.Property(x => x.Os).HasMaxLength(200);
        b.Property(x => x.Cpu).HasMaxLength(200);
        b.Property(x => x.AgentVersion).HasMaxLength(40);
        b.Property(x => x.RevokedReason).HasMaxLength(200);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}
