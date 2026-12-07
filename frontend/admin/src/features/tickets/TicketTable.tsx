import { Button, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { TicketPriorityTag, TicketStatusTag } from '../../components/StatusTags';
import { categoryLabel } from '../../constants/tickets';
import type { TicketListItem } from '../../types/ticket';
import { formatDateTime } from '../../utils/format';

const { Text } = Typography;

/** Props cấu hình bảng danh sách ticket dùng chung cho Employee, Technician và Admin. */
export interface TicketTableProps {
  rows: TicketListItem[];
  loading: boolean;
  page: number;
  pageSize: number;
  total: number;
  onPageChange: (page: number) => void;
  onSelectTicket: (id: string) => void;
  emptyText: string;
  scrollX: number;
  size?: 'small' | 'middle' | 'large';
  showCreator?: boolean;
  creatorWidth?: number;
  showAssignee?: boolean;
  assetWidth?: number;
  actionLabel?: string;
  actionWidth?: number;
  actionPrimaryGhost?: boolean;
  showTotal?: boolean;
}

/** Bảng hiển thị danh sách yêu cầu hỗ trợ với cấu hình cột linh hoạt theo vai trò. */
export default function TicketTable({
  rows,
  loading,
  page,
  pageSize,
  total,
  onPageChange,
  onSelectTicket,
  emptyText,
  scrollX,
  size,
  showCreator = false,
  creatorWidth = 150,
  showAssignee = false,
  assetWidth = 130,
  actionLabel = 'Xem',
  actionWidth = 80,
  actionPrimaryGhost = false,
  showTotal = false,
}: TicketTableProps) {
  const columns: ColumnsType<TicketListItem> = [
    {
      title: 'Mã',
      dataIndex: 'ticketNumber',
      width: 130,
      render: (value: string) => <Text code>{value}</Text>,
    },
    {
      title: 'Tiêu đề',
      dataIndex: 'title',
      ellipsis: true,
      render: (value: string, row) => (
        <button className="table-link" onClick={() => onSelectTicket(row.id)}>
          {value}
        </button>
      ),
    },
    {
      title: 'Thiết bị',
      key: 'asset',
      width: assetWidth,
      render: (_, row) => (row.assetCode ? <Tag>{row.assetCode}</Tag> : <Text type="secondary">—</Text>),
    },
    {
      title: 'Danh mục',
      dataIndex: 'category',
      width: 110,
      render: value => categoryLabel(value),
    },
    {
      title: 'Ưu tiên',
      dataIndex: 'priority',
      width: 100,
      render: value => <TicketPriorityTag priority={value} />,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      width: 120,
      render: value => <TicketStatusTag status={value} />,
    },
    ...(showCreator
      ? [{ title: 'Người tạo', dataIndex: 'createdByName', width: creatorWidth }]
      : []),
    ...(showAssignee
      ? [
          {
            title: 'Người xử lý',
            dataIndex: 'assignedToName',
            width: 150,
            render: (value: string | null | undefined) =>
              value ?? <Text type="secondary">Chưa phân công</Text>,
          },
        ]
      : []),
    {
      title: 'Cập nhật',
      dataIndex: 'updatedAt',
      width: 170,
      render: (value: string | null, row) => formatDateTime(value ?? row.createdAt),
    },
    {
      title: '',
      key: 'actions',
      width: actionWidth,
      render: (_, row) => (
        <Button
          size="small"
          type={actionPrimaryGhost ? 'primary' : 'default'}
          ghost={actionPrimaryGhost}
          onClick={() => onSelectTicket(row.id)}
        >
          {actionLabel}
        </Button>
      ),
    },
  ];

  return (
    <Table<TicketListItem>
      rowKey="id"
      size={size}
      loading={loading}
      dataSource={rows}
      columns={columns}
      scroll={{ x: scrollX }}
      locale={{ emptyText }}
      pagination={{
        current: page,
        pageSize,
        total,
        showSizeChanger: false,
        showTotal: showTotal ? count => `${count} yêu cầu` : undefined,
        onChange: onPageChange,
      }}
    />
  );
}
