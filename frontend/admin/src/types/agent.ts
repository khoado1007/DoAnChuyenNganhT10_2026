/** Chế độ hoạt động của Agent đăng ký trên tài sản. */
export type AgentMode = 'real' | 'simulated';

/** Chính sách hiện hành của Agent trên máy chủ. */
export type AgentPolicy = 'active' | 'disabled' | 'revoked' | string;

/** Thông tin Agent đã đăng ký trả về từ API. */
export interface AgentResponse {
  id: string;
  assetId: string;
  instanceId: string;
  assetCode: string;
  assetStatus: string;
  mode: AgentMode;
  policy: AgentPolicy;
  connectivity?: string;
  lastSeenAt?: string | null;
  hostname: string;
  os: string;
  cpu: string;
  ramBytes: number;
  agentVersion: string;
  revokedAt?: string | null;
  revokedReason?: string | null;
}

/** Token dùng một lần để đăng ký mới hoặc phục hồi Agent. */
export interface AgentTokenResponse {
  token: string;
  expiresAt: string;
}

/** Yêu cầu cấp token đăng ký Agent mới. */
export interface IssueEnrollmentTokenRequest {
  assetId: string;
  mode: AgentMode;
}

/** Yêu cầu cấp lại token phục hồi và thu hồi Agent cũ. */
export interface IssueRecoveryTokenRequest {
  assetId: string;
  mode: AgentMode;
  reason: string;
}
