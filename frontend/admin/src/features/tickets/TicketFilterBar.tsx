import { SearchOutlined } from '@ant-design/icons';
import { Button, Input, Select, Space } from 'antd';
import {
  TICKET_CATEGORY_OPTIONS,
  TICKET_PRIORITY_OPTIONS,
  TICKET_STATUS_OPTIONS,
} from '../../constants/tickets';
import type { TicketFilters } from '../../types/ticket';

/** Props cho thanh lọc danh sách ticket dùng chung giữa Admin và Kỹ thuật viên. */
export interface TicketFilterBarProps {
  draft: TicketFilters;
  onDraftChange: (next: TicketFilters) => void;
  onSearch: () => void;
  onReset: () => void;
  showSearchIcon?: boolean;
}

/** Thanh bộ lọc tìm kiếm theo mã/tiêu đề, trạng thái, danh mục và mức ưu tiên ticket. */
export default function TicketFilterBar({
  draft,
  onDraftChange,
  onSearch,
  onReset,
  showSearchIcon = false,
}: TicketFilterBarProps) {
  return (
    <Space wrap style={{ marginBottom: 16 }}>
      <Input.Search
        aria-label="Tìm ticket"
        allowClear
        maxLength={100}
        placeholder="Mã hoặc tiêu đề"
        style={{ width: 240 }}
        value={draft.search}
        onChange={event => onDraftChange({ ...draft, search: event.target.value })}
        onSearch={() => onSearch()}
      />
      <Select
        aria-label="Trạng thái ticket"
        allowClear
        placeholder="Trạng thái"
        style={{ width: 150 }}
        value={draft.status || undefined}
        onChange={value => onDraftChange({ ...draft, status: value ?? '' })}
        options={TICKET_STATUS_OPTIONS}
      />
      <Select
        aria-label="Danh mục ticket"
        allowClear
        placeholder="Danh mục"
        style={{ width: 150 }}
        value={draft.category || undefined}
        onChange={value => onDraftChange({ ...draft, category: value ?? '' })}
        options={TICKET_CATEGORY_OPTIONS}
      />
      <Select
        aria-label="Ưu tiên ticket"
        allowClear
        placeholder="Ưu tiên"
        style={{ width: 140 }}
        value={draft.priority || undefined}
        onChange={value => onDraftChange({ ...draft, priority: value ?? '' })}
        options={TICKET_PRIORITY_OPTIONS}
      />
      <Button
        type="primary"
        icon={showSearchIcon ? <SearchOutlined /> : undefined}
        aria-label="Lọc"
        onClick={onSearch}
      >
        Lọc
      </Button>
      <Button onClick={onReset}>Đặt lại</Button>
    </Space>
  );
}
