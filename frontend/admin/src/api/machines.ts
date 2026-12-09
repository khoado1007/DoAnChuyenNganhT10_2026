import { isDemoMode } from '../demo/mode';
import type { MachineLockResponse } from '../types/asset';
import type {
  DeviceSession,
  DeviceSessionRef,
  FileOperation,
  Machine,
  MachineFileDetailsResponse,
  MachineProfile,
  RemoveSoftwareApproval,
} from '../types/machine';
import type { MachineInformation } from '../types/machine-information';
import { createUuid } from '../utils/uuid';
import { api, deviceSessions, getToken } from './http';

const MACHINE_PAGE_SEQUENCE_KEY = 'itdesk.machinePageSequence';

/** Lấy danh sách các máy công ty khả dụng để chọn đăng nhập mô phỏng. */
export function listMachines(signal?: AbortSignal): Promise<Machine[]> {
  return api<Machine[]>('/machines', { signal });
}

/** Mở phiên làm việc mới cho tài khoản hiện tại trên một máy cụ thể. */
export function startMachineSession(deviceId: string, signal?: AbortSignal): Promise<DeviceSession> {
  return api<DeviceSession>(`/machines/${encodeURIComponent(deviceId)}/sessions`, {
    method: 'POST',
    body: '{}',
    signal,
  });
}

/** Kết thúc phiên làm việc trên máy thông qua header `X-Device-Session`. */
export function endMachineSession(saved: DeviceSessionRef): Promise<void> {
  return api(`/machines/${encodeURIComponent(saved.deviceId)}/logout`, {
    method: 'POST',
    headers: { 'X-Device-Session': saved.sessionId },
  });
}

/**
 * Báo tín hiệu rời trang (`leaving = true`) hoặc quay lại (`leaving = false`) cho phiên máy.
 * Số thứ tự `itdesk.machinePageSequence` tăng dần trong tab bảo vệ phiên khỏi tín hiệu `pagehide`
 * đến máy chủ sau yêu cầu khôi phục trang.
 */
export async function reportMachinePage(leaving: boolean): Promise<void> {
  const saved = deviceSessions.read();
  if (!saved || !getToken() || isDemoMode) return;
  const sequence = Number(sessionStorage.getItem(MACHINE_PAGE_SEQUENCE_KEY) || 0) + 1;
  sessionStorage.setItem(MACHINE_PAGE_SEQUENCE_KEY, String(sequence));
  await api(`/machines/${encodeURIComponent(saved.deviceId)}/page`, {
    method: 'POST',
    keepalive: leaving,
    headers: { 'X-Device-Session': saved.sessionId },
    body: JSON.stringify({ sequence, leaving }),
  });
}

/** Lấy ảnh chụp profile (danh sách file và quota hiện tại) của phiên máy. */
export function getProfileSnapshot(
  deviceId: string,
  sessionId: string,
  signal?: AbortSignal,
): Promise<MachineProfile> {
  return api<MachineProfile>(`/machines/${encodeURIComponent(deviceId)}/profile`, {
    headers: { 'X-Device-Session': sessionId },
    signal,
  });
}

/**
 * Thực thi một thao tác file trên profile mô phỏng.
 * Tự gán `requestId` UUID nếu người gọi chưa truyền sẵn để đảm bảo tính idempotent khi thử lại.
 */
export function executeProfileOperation(
  deviceId: string,
  sessionId: string,
  operation: FileOperation,
  signal?: AbortSignal,
): Promise<MachineProfile> {
  return api<MachineProfile>(`/machines/${encodeURIComponent(deviceId)}/files/operations`, {
    method: 'POST',
    headers: { 'X-Device-Session': sessionId },
    body: JSON.stringify({ ...operation, requestId: operation.requestId ?? createUuid() }),
    signal,
  });
}

/** Lấy thông tin tài sản, cấu hình phần cứng và danh sách phần mềm mô phỏng của máy. */
export function getMachineInformation(
  deviceId: string,
  sessionId: string,
  signal?: AbortSignal,
): Promise<MachineInformation> {
  return api<MachineInformation>(`/machines/${encodeURIComponent(deviceId)}/information`, {
    headers: { 'X-Device-Session': sessionId },
    signal,
  });
}

/** Lấy danh sách metadata file và lịch sử thao tác file trên máy (có phân trang riêng). */
export function getMachineFileDetails(
  deviceId: string,
  sessionId: string,
  filesPage: number,
  historyPage: number,
  signal?: AbortSignal,
): Promise<MachineFileDetailsResponse> {
  const params = new URLSearchParams({
    filesPage: String(filesPage),
    historyPage: String(historyPage),
  });
  return api<MachineFileDetailsResponse>(
    `/machines/${encodeURIComponent(deviceId)}/file-details?${params}`,
    {
      headers: { 'X-Device-Session': sessionId },
      signal,
    },
  );
}

/** Xóa một phần mềm mô phỏng khỏi máy sau khi có thông tin xác nhận tài khoản Admin. */
export function removeMachineSoftware(
  deviceId: string,
  sessionId: string,
  softwareId: string,
  approval: RemoveSoftwareApproval,
  signal?: AbortSignal,
): Promise<MachineInformation> {
  return api<MachineInformation>(
    `/machines/${encodeURIComponent(deviceId)}/software/${encodeURIComponent(softwareId)}/remove`,
    {
      method: 'POST',
      headers: { 'X-Device-Session': sessionId },
      body: JSON.stringify(approval),
      signal,
    },
  );
}

/** Kiểm tra trạng thái khóa bảo mật và số lượng file đã mã hóa của một máy. */
export function getMachineLockStatus(
  deviceId: string,
  signal?: AbortSignal,
): Promise<MachineLockResponse> {
  return api<MachineLockResponse>(`/machines/${encodeURIComponent(deviceId)}/lock`, { signal });
}

/** Khóa máy, đóng toàn bộ phiên nhân viên và mã hóa dữ liệu file nhân viên trên máy. */
export function lockMachine(deviceId: string, reason: string | null): Promise<MachineLockResponse> {
  return api<MachineLockResponse>(`/machines/${encodeURIComponent(deviceId)}/lock`, {
    method: 'POST',
    body: JSON.stringify({ reason }),
    timeoutMs: 90_000,
  });
}

/** Mở khóa máy và giải mã dữ liệu file nhân viên về nguyên trạng. */
export function unlockMachine(deviceId: string): Promise<MachineLockResponse> {
  return api<MachineLockResponse>(`/machines/${encodeURIComponent(deviceId)}/unlock`, {
    method: 'POST',
    body: '{}',
    timeoutMs: 90_000,
  });
}
