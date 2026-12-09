import { ArrowRightOutlined } from '@ant-design/icons';
import { Button, Card, Empty, Skeleton, Tag } from 'antd';
import { TicketPriorityTag, TicketStatusTag } from '../components/StatusTags';
import type { DashboardTicketItem } from '../types/dashboard';
import { formatDateTime } from '../utils/format';

/** Props tối thiểu cho khối danh sách yêu cầu hỗ trợ đang mở cần chú ý (SRP + ISP). */
export interface DashboardRecentTicketsProps {
  tickets: DashboardTicketItem[] | undefined;
  openCount: number;
  loading: boolean;
  onOpenTickets: () => void;
}

/** Hiển thị 5 yêu cầu hỗ trợ đang mở mới nhất ngay trên trang Tổng quan. */
export default function DashboardRecentTickets({
  tickets,
  openCount,
  loading,
  onOpenTickets,
}: DashboardRecentTicketsProps) {
  const rows = tickets ?? [];

  return (
    <Card
      title="Yêu cầu hỗ trợ đang mở"
      extra={
        <Button type="link" size="small" onClick={onOpenTickets}>
          Xem tất cả ({openCount}) <ArrowRightOutlined />
        </Button>
      }
    >
      {loading && !tickets ? (
        <Skeleton active paragraph={{ rows: 4 }} />
      ) : rows.length === 0 ? (
        <Empty
          image={Empty.PRESENTED_IMAGE_SIMPLE}
          description="Không có yêu cầu hỗ trợ tồn đọng."
        />
      ) : (
        <div className="dashboard-ticket-list">
          {rows.map(item => (
            <button
              type="button"
              key={item.id}
              className="dashboard-ticket-row"
              onClick={onOpenTickets}
            >
              <div className="dashboard-ticket-main">
                <div className="dashboard-ticket-meta">
                  <span className="mono-code">{item.ticketNumber}</span>
                  <TicketPriorityTag priority={item.priority} />
                  <TicketStatusTag status={item.status} />
                </div>
                <strong className="dashboard-ticket-title">{item.title}</strong>
                <span className="dashboard-ticket-sub">
                  Người gửi: {item.createdByName} ·{' '}
                  {item.assignedToName ? (
                    <>Phụ trách: {item.assignedToName}</>
                  ) : (
                    <Tag color="orange" style={{ marginInlineStart: 4 }}>
                      Chưa phân công
                    </Tag>
                  )}
                </span>
              </div>
              <span className="dashboard-ticket-date tabular-nums">
                {formatDateTime(item.createdAt)}
              </span>
            </button>
          ))}
        </div>
      )}
    </Card>
  );
}
