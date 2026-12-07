import { Divider, List, Typography } from 'antd';
import { statusLabel } from '../../constants/tickets';
import type { TicketHistory } from '../../types/ticket';
import { formatDateTime } from '../../utils/format';

const { Text } = Typography;

/** Hiển thị danh sách lịch sử chuyển trạng thái và phân công của ticket. */
export default function TicketHistoryList({ history }: { history: TicketHistory[] }) {
  return (
    <>
      <Divider orientation="left">Lịch sử trạng thái</Divider>
      <List
        size="small"
        dataSource={history}
        locale={{ emptyText: 'Chưa có chuyển trạng thái.' }}
        renderItem={item => (
          <List.Item>
            <Text>
              {statusLabel(item.fromStatus)} → <Text strong>{statusLabel(item.toStatus)}</Text> ·{' '}
              {item.changedByUsername} · {formatDateTime(item.changedAt)}
            </Text>
            {item.note && <Text type="secondary">Ghi chú: {item.note}</Text>}
          </List.Item>
        )}
      />
    </>
  );
}
