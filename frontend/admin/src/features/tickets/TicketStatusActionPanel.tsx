import { Button, Divider, Input, Popconfirm, Space } from 'antd';
import { nextTicketAction, statusLabel } from '../../constants/tickets';
import type { TicketStatus } from '../../types/ticket';

const { TextArea } = Input;

/** Props cho khung chuyển trạng thái và mở lại xử lý ticket (Admin / Kỹ thuật viên). */
export interface TicketStatusActionPanelProps {
  status: TicketStatus;
  title: string;
  resolution: string;
  onResolutionChange: (value: string) => void;
  note: string;
  onNoteChange: (value: string) => void;
  busy: boolean;
  onSubmitStatus: () => void;
  onSubmitReopen: () => void;
}

/** Khung thao tác chuyển sang bước tiếp theo hợp lệ hoặc mở lại ticket `Resolved -> InProgress`. */
export default function TicketStatusActionPanel({
  status,
  title,
  resolution,
  onResolutionChange,
  note,
  onNoteChange,
  busy,
  onSubmitStatus,
  onSubmitReopen,
}: TicketStatusActionPanelProps) {
  const next = nextTicketAction(status);
  if (!next) return null;

  return (
    <div className="ticket-action-panel">
      <Divider orientation="left">{title}</Divider>
      {next.needsResolution && (
        <TextArea
          aria-label="Kết quả xử lý"
          rows={3}
          maxLength={4000}
          value={resolution}
          onChange={event => onResolutionChange(event.target.value)}
          placeholder="Mô tả kết quả xử lý (bắt buộc khi hoàn tất)"
          style={{ marginBottom: 8 }}
        />
      )}
      <Input
        aria-label="Ghi chú chuyển trạng thái"
        maxLength={500}
        value={note}
        onChange={event => onNoteChange(event.target.value)}
        placeholder="Ghi chú cho lần chuyển trạng thái (không bắt buộc)"
        style={{ marginBottom: 8 }}
      />
      <Space wrap>
        <Popconfirm
          title={`Chuyển sang ${statusLabel(next.status)}?`}
          okText="Xác nhận"
          cancelText="Hủy"
          onConfirm={onSubmitStatus}
        >
          <Button type="primary" loading={busy}>
            {next.label}
          </Button>
        </Popconfirm>
        {status === 'Resolved' && (
          <Popconfirm
            title="Mở lại ticket về trạng thái Đang xử lý?"
            okText="Mở lại"
            cancelText="Hủy"
            onConfirm={onSubmitReopen}
          >
            <Button loading={busy}>Mở lại xử lý</Button>
          </Popconfirm>
        )}
      </Space>
    </div>
  );
}
