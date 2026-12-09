import { Tag } from 'antd';
import { ASSET_STATUS_COLORS, ASSET_STATUS_LABELS, LOCK_STATE_TAGS } from '../constants/assets';
import { priorityColor, priorityLabel, statusColor, statusLabel } from '../constants/tickets';
import {
  USER_ROLE_COLORS,
  USER_ROLE_LABELS,
  USER_STATUS_COLORS,
  USER_STATUS_LABELS,
} from '../constants/users';
import type { AssetStatus, MachineLockState } from '../types/asset';
import type { UserRole, UserStatus } from '../types/auth';
import type { TicketPriority, TicketStatus } from '../types/ticket';

/** Hiển thị nhãn Tag màu theo trạng thái vòng đời ticket. */
export function TicketStatusTag({ status }: { status: TicketStatus }) {
  return <Tag color={statusColor(status)}>{statusLabel(status)}</Tag>;
}

/** Hiển thị nhãn Tag màu theo mức độ ưu tiên ticket (tùy chọn tiền tố `'Ưu tiên '`). */
export function TicketPriorityTag({
  priority,
  prefixed = false,
}: {
  priority: TicketPriority;
  prefixed?: boolean;
}) {
  const label = priorityLabel(priority);
  return (
    <Tag color={priorityColor(priority)}>
      {prefixed ? `Ưu tiên ${label.toLowerCase()}` : label}
    </Tag>
  );
}

/** Hiển thị nhãn Tag màu theo vòng đời tài sản (`Available`, `Assigned`, `UnderMaintenance`, ...). */
export function AssetStatusTag({ status }: { status: AssetStatus }) {
  return <Tag color={ASSET_STATUS_COLORS[status]}>{ASSET_STATUS_LABELS[status]}</Tag>;
}

/** Hiển thị nhãn Tag trạng thái khóa bảo mật của máy trạm. */
export function LockStateTag({
  state,
  detailed = false,
}: {
  state?: MachineLockState;
  detailed?: boolean;
}) {
  const resolved = state ? LOCK_STATE_TAGS[state] ?? LOCK_STATE_TAGS.Unlocked : LOCK_STATE_TAGS.Unlocked;
  return <Tag color={resolved.color}>{detailed ? resolved.detailedLabel : resolved.label}</Tag>;
}

/** Hiển thị nhãn Tag vai trò tài khoản (`Admin`, `Technician`, `Employee`). */
export function UserRoleTag({ role }: { role: UserRole }) {
  return <Tag color={USER_ROLE_COLORS[role]}>{USER_ROLE_LABELS[role] ?? role}</Tag>;
}

/** Hiển thị nhãn Tag trạng thái hoạt động của tài khoản (`Active`, `Locked`, `Inactive`). */
export function UserStatusTag({ status }: { status: UserStatus }) {
  return <Tag color={USER_STATUS_COLORS[status]}>{USER_STATUS_LABELS[status] ?? status}</Tag>;
}
