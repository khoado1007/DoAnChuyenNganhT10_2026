/** Phân loại phần mềm khai báo trên máy mô phỏng. */
export type SoftwareKind = 'App' | 'Service';

/** Thông tin một phần mềm hoặc dịch vụ khai báo trên máy. */
export interface Software {
  id?: string | null;
  kind?: SoftwareKind | null;
  name: string;
  version: string | null;
  type: string | null;
  vulnerabilities: string | null;
  lastUsedAt: string | null;
  filePath: string | null;
}

/** Cấu hình phần cứng và danh sách phần mềm mô phỏng do Admin quản lý. */
export interface MachineSpecification {
  revision?: string;
  operatingSystem: string | null;
  processor: string | null;
  memoryGb: number | null;
  diskTotalGb: number | null;
  diskFreeGb: number | null;
  diskEncryption: boolean | null;
  collectorVersion: string | null;
  privateIp: string | null;
  publicIp: string | null;
  lastRestartedAt: string | null;
  software: Software[];
}

/** Thông tin đầy đủ của máy (gồm tài sản và cấu hình mô phỏng). */
export interface MachineInformation extends MachineSpecification {
  assetId: string;
  assetCode: string;
  name: string;
  status: string;
  serialNumber: string;
  manufacturer: string;
  model: string;
  createdAt: string;
  updatedAt: string | null;
}

/** Phần mềm đầu vào cho thao tác khai báo hàng loạt. */
export interface BulkSoftwareItemInput {
  name: string;
  kind: SoftwareKind;
  version: string | null;
  filePath: string | null;
}

/** Payload thêm phần mềm hàng loạt cho nhiều máy. */
export interface BulkSoftwareRequest {
  assetIds: string[];
  software: BulkSoftwareItemInput[];
}

/** Kết quả thêm phần mềm cho từng máy. */
export interface BulkSoftwareMachineResult {
  assetId: string;
  assetName: string;
  added: number;
  skipped: number;
}

/** Tổng hợp kết quả sau khi thêm phần mềm hàng loạt. */
export interface BulkSoftwareResult {
  machines: BulkSoftwareMachineResult[];
  added: number;
  skipped: number;
}
