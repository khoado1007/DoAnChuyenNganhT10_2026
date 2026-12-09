using ITManagement.Domain.Entities.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ITManagement.Infrastructure.Persistence.Configurations;

/// <summary>Cấu hình EF Core cho bảng <c>app_audit_events</c>.</summary>
public sealed class AppAuditEventConfiguration : IEntityTypeConfiguration<AppAuditEvent>
{
    public void Configure(EntityTypeBuilder<AppAuditEvent> b)
    {
        b.ToTable("app_audit_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.Action).HasMaxLength(100);
        b.Property(x => x.TargetLabel).HasMaxLength(256);
        b.Property(x => x.Details).HasMaxLength(512);
        b.HasIndex(x => x.CreatedAt);
    }
}
