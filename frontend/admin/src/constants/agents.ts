import type { AgentMode } from '../types/agent';

/** Tùy chọn chế độ vận hành khi cấp token đăng ký hoặc phục hồi Agent. */
export const AGENT_MODE_OPTIONS: { value: AgentMode; label: string }[] = [
  { value: 'real', label: 'Real — máy thực' },
  { value: 'simulated', label: 'Simulated — dữ liệu giả lập' },
];

/** Siêu dữ liệu Tag hiển thị cho chế độ Agent. */
export const AGENT_MODE_TAGS: Record<AgentMode, { label: string; color: string }> = {
  real: { label: 'Real', color: 'blue' },
  simulated: { label: 'Simulated', color: 'orange' },
};

/** Siêu dữ liệu Tag hiển thị cho chính sách Agent. */
export const AGENT_POLICY_TAGS: Record<'active' | 'revoked' | 'disabled', { label: string; color: string }> = {
  active: { label: 'Hoạt động', color: 'blue' },
  revoked: { label: 'Đã thu hồi', color: 'magenta' },
  disabled: { label: 'Đã vô hiệu hóa', color: 'default' },
};

/** Lý do mặc định điền sẵn khi mở modal cấp lại token phục hồi Agent. */
export const DEFAULT_AGENT_RECOVERY_REASON = 'Cài lại máy hoặc mất cấu hình';

/** Lấy nhãn và màu Tag cho giá trị chính sách Agent từ API. */
export function getAgentPolicyTag(policy: string): { label: string; color: string } {
  if (policy === 'revoked') return AGENT_POLICY_TAGS.revoked;
  if (policy === 'active') return AGENT_POLICY_TAGS.active;
  return AGENT_POLICY_TAGS.disabled;
}
