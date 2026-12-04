export type AssetType = 'Desktop' | 'Laptop' | 'Server' | 'Printer' | 'NetworkDevice' | 'Other';
export type AssetStatus = 'Available' | 'Assigned' | 'UnderMaintenance' | 'Retired' | 'Disabled';
export type MachineLockState = 'Unlocked' | 'Locking' | 'Locked' | 'Unlocking';
export interface CreateAssetRequest {
  assetCode: string; name: string; type: AssetType;
  serialNumber?: string; manufacturer?: string; model?: string; location?: string; notes?: string;
}
export interface AssetResponse {
  id: string; assetCode: string; name: string; type: AssetType; status: AssetStatus;
  serialNumber: string; manufacturer: string; model: string; location: string; notes: string;
  createdAt: string; updatedAt: string | null;
  lockState?: MachineLockState; lockedAt?: string | null; lockReason?: string | null;
}
export interface MachineLockResponse {
  assetId: string; lockState: MachineLockState; locked: boolean;
  lockedAt: string | null; lockedById: string | null; lockedByName: string | null;
  reason: string | null; encryptedFiles: number;
}
