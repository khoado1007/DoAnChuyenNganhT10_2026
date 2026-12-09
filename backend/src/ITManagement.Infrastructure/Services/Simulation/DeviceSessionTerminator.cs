using ITManagement.Application.Common.Interfaces;
using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ITManagement.Infrastructure.Services.Simulation;

/// <inheritdoc />
internal sealed class DeviceSessionTerminator(AppDbContext db) : IDeviceSessionTerminator
{
    /// <inheritdoc />
    public Task TerminateForUserAsync(Guid userId, DateTime endedAt, CancellationToken ct = default) =>
        db.DeviceSessions
            .Where(s => s.UserId == userId && s.EndedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, endedAt), ct);

    /// <inheritdoc />
    public Task TerminateForUserOnAssetAsync(Guid userId, Guid assetId, DateTime endedAt, CancellationToken ct = default) =>
        db.DeviceSessions
            .Where(s => s.AssetId == assetId && s.UserId == userId && s.EndedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, endedAt), ct);
}
