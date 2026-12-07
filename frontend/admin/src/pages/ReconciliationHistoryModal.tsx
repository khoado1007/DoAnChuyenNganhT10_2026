import { Button, Modal, Table } from 'antd';
import { RECONCILIATION_ACTION_LABELS } from '../constants/audit';
import type { ReconciliationAudit } from '../types/quota';
import { formatDateTime } from '../utils/format';

/** Props cho modal xem lịch sử đối soát quota của profile Agent cũ. */
export interface ReconciliationHistoryModalProps {
  title: string;
  rows: ReconciliationAudit[];
  onClose: () => void;
}

/** Hiển thị danh sách các sự kiện đối soát quota theo thứ tự thời gian. */
export default function ReconciliationHistoryModal({
  title,
  rows,
  onClose,
}: ReconciliationHistoryModalProps) {
  return (
    <Modal
      title={title}
      open={Boolean(title)}
      onCancel={onClose}
      footer={<Button onClick={onClose}>Đóng</Button>}
      width={760}
      destroyOnHidden
    >
      <Table<ReconciliationAudit>
        size="small"
        scroll={{ x: 550 }}
        rowKey={row => `${row.createdAt}-${row.action}-${row.actor}`}
        dataSource={rows}
        pagination={false}
        locale={{ emptyText: 'Chưa có yêu cầu đối soát.' }}
        columns={[
          {
            title: 'Thời gian',
            render: (_, row) => formatDateTime(row.createdAt),
          },
          {
            title: 'Thao tác',
            render: (_, row) => RECONCILIATION_ACTION_LABELS[row.action] ?? row.action,
          },
          {
            title: 'Người yêu cầu',
            render: (_, row) => row.actor ?? 'Tài khoản không còn khả dụng',
          },
        ]}
      />
    </Modal>
  );
}
