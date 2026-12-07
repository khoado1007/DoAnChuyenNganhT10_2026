import { UserSwitchOutlined } from '@ant-design/icons';
import { Button, Input, Select, Space, Typography } from 'antd';
import type { UserResponse } from '../../types/auth';

const { Text } = Typography;

/** Thông tin kỹ thuật viên tối thiểu cần để hiển thị danh sách phân công (ISP). */
export type TechnicianOption = Pick<UserResponse, 'id' | 'fullName' | 'username'>;

/** Props cho khung phân công kỹ thuật viên của Quản trị viên. */
export interface TicketAssignPanelProps {
  technicians: TechnicianOption[];
  currentAssigneeId: string | null;
  assigneeId: string | null;
  onAssigneeChange: (value: string | null) => void;
  note: string;
  onNoteChange: (value: string) => void;
  busy: boolean;
  onSubmit: () => void;
}

/** Khung chọn hoặc hủy phân công kỹ thuật viên xử lý ticket kèm ghi chú tùy chọn. */
export default function TicketAssignPanel({
  technicians,
  currentAssigneeId,
  assigneeId,
  onAssigneeChange,
  note,
  onNoteChange,
  busy,
  onSubmit,
}: TicketAssignPanelProps) {
  const unchanged = assigneeId === currentAssigneeId && !note.trim();

  return (
    <div style={{ marginTop: 12, padding: '12px 16px', background: '#f5f7fa', borderRadius: 6 }}>
      <Space wrap align="center" style={{ width: '100%', justifyContent: 'space-between' }}>
        <Space wrap>
          <Text strong>
            <UserSwitchOutlined style={{ marginRight: 6 }} />
            Phân công Kỹ thuật viên:
          </Text>
          <Select
            aria-label="Chọn kỹ thuật viên"
            allowClear
            placeholder="Chưa phân công"
            style={{ minWidth: 200 }}
            value={assigneeId || undefined}
            onChange={value => onAssigneeChange(value ?? null)}
            options={technicians.map(tech => ({
              value: tech.id,
              label: `${tech.fullName} (${tech.username})`,
            }))}
          />
          <Input
            aria-label="Ghi chú phân công"
            placeholder="Ghi chú (tùy chọn)"
            style={{ width: 200 }}
            value={note}
            onChange={event => onNoteChange(event.target.value)}
          />
        </Space>
        <Button
          type="primary"
          ghost
          loading={busy}
          disabled={unchanged}
          onClick={onSubmit}
        >
          Lưu phân công
        </Button>
      </Space>
    </div>
  );
}
