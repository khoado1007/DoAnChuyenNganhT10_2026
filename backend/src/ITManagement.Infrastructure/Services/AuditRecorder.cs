using ITManagement.Application.Common.Interfaces;
using ITManagement.Domain.Entities.Simulation;
using ITManagement.Infrastructure.Persistence;

namespace ITManagement.Infrastructure.Services;

/// <inheritdoc />
internal sealed class AuditRecorder(AppDbContext db, TimeProvider clock) : IAuditRecorder
{
    private const int MaxTargetLabelLength = 256;
    private const int MaxDetailsLength = 512;

    /// <inheritdoc />
    public void Record(
        Guid? actorId,
        string action,
        Guid resourceId,
        string? targetLabel = null,
        string? details = null,
        DateTime? createdAt = null)
    {
        db.AppAuditEvents.Add(new AppAuditEvent
        {
            ActorId = actorId,
            Action = action,
            ResourceId = resourceId,
            TargetLabel = Normalize(targetLabel, MaxTargetLabelLength),
            Details = Normalize(details, MaxDetailsLength),
            CreatedAt = createdAt ?? clock.GetUtcNow().UtcDateTime
        });
    }

    private static string? Normalize(string? raw, int maxLength)
    {
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
