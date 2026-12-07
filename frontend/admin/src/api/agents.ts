import type {
  AgentResponse,
  AgentTokenResponse,
  IssueEnrollmentTokenRequest,
  IssueRecoveryTokenRequest,
} from '../types/agent';
import { api } from './http';

/** Lấy danh sách toàn bộ Agent đã đăng ký trên hệ thống. */
export function listAgents(signal?: AbortSignal): Promise<AgentResponse[]> {
  return api<AgentResponse[]>('/agents', { signal });
}

/** Cấp token dùng một lần (hiệu lực 15 phút) để đăng ký Agent mới cho tài sản. */
export function issueEnrollmentToken(
  payload: IssueEnrollmentTokenRequest,
): Promise<AgentTokenResponse> {
  return api<AgentTokenResponse>('/agents/enrollment-tokens', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Cấp lại token phục hồi và thu hồi vĩnh viễn Agent cũ của tài sản. */
export function issueRecoveryToken(
  payload: IssueRecoveryTokenRequest,
): Promise<AgentTokenResponse> {
  return api<AgentTokenResponse>('/agents/recovery-tokens', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

/** Vô hiệu hóa một Agent đang hoạt động (giữ nguyên lịch sử). */
export function disableAgent(agentId: string): Promise<void> {
  return api(`/agents/${encodeURIComponent(agentId)}/disable`, { method: 'POST' });
}
