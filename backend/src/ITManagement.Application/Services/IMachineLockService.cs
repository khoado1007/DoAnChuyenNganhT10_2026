using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Application.Services;

public interface IMachineLockService
{
    Task<MachineLockResponse> GetAsync(Guid assetId, CancellationToken ct);
    Task<MachineLockResponse> LockAsync(Guid assetId, LockMachineRequest request, CancellationToken ct);
    Task<MachineLockResponse> UnlockAsync(Guid assetId, CancellationToken ct);
}
