import { useState } from 'react';
import { ReloadOutlined, SearchOutlined } from '@ant-design/icons';
import { Alert, Button, DatePicker, Select, Space, Table, Tag, Tooltip, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import type { Dayjs } from 'dayjs';
import { listAuditLogs } from '../api/audit';
import {
  AUDIT_ACTION_COLORS,
  AUDIT_ACTION_LABELS,
  AUDIT_ACTION_OPTIONS,
} from '../constants/audit';
import { useAdminUsers } from '../hooks/useAdminUsers';
import { useAsyncData } from '../hooks/useAsyncData';
import type { PagedResult } from '../types/api';
import type { AuditLogRow } from '../types/file';
import { formatDateTime } from '../utils/format';

const { RangePicker } = DatePicker;
const { Text } = Typography;

const PAGE_SIZE = 50;
const EMPTY_APPLIED = { from: '', to: '', action: '', actor: '' };

/** Trang tra cứu nhật ký thao tác file dành cho quản trị viên (cả API thật và demo server). */
export default function AuditLogPage() {
  const [page, setPage] = useState(1);
  const [dateRange, setDateRange] = useState<[Dayjs | null, Dayjs | null]>([null, null]);
  const [actionFilter, setActionFilter] = useState('');
  const [actor, setActor] = useState('');
  const [applied, setApplied] = useState(EMPTY_APPLIED);

  const userFilters = useAdminUsers();
  const invalidDates = Boolean(dateRange[0] && dateRange[1] && dateRange[0].isAfter(dateRange[1]));

  const { data, loading, error, reload } = useAsyncData<PagedResult<AuditLogRow> | null>(
    signal =>
      listAuditLogs(
        {
          page,
          pageSize: PAGE_SIZE,
          from: applied.from || undefined,
          to: applied.to || undefined,
          action: applied.action || undefined,
          actorId: applied.actor || undefined,
        },
        signal,
      ),
    [page, applied],
    {
      initialData: null,
      resetOnLoad: true,
      fallbackError: 'Không tải được nhật ký thao tác.',
    },
  );

  function search() {
    if (invalidDates) return;
    setApplied({
      from: dateRange[0]?.toISOString() ?? '',
      to: dateRange[1]?.toISOString() ?? '',
      action: actionFilter,
      actor,
    });
    setPage(1);
    reload();
  }

  function reset() {
    setDateRange([null, null]);
    setActionFilter('');
    setActor('');
    setApplied(EMPTY_APPLIED);
    setPage(1);
    reload();
  }

  const columns: ColumnsType<AuditLogRow> = [
    {
      title: 'Thời gian',
      dataIndex: 'createdAt',
      width: 180,
      render: (value: string) => <Text style={{ fontSize: 13 }}>{formatDateTime(value)}</Text>,
    },
    {
      title: 'Thao tác',
      dataIndex: 'action',
      width: 220,
      render: (value: string) => (
        <Tag color={AUDIT_ACTION_COLORS[value] ?? 'default'}>
          {AUDIT_ACTION_LABELS[value] ?? value}
        </Tag>
      ),
    },
    {
      title: 'Người thực hiện',
      dataIndex: 'actorName',
      width: 180,
      render: (value: string | null, row) =>
        value ? (
          <Text>{value}</Text>
        ) : (
          <Text type="secondary">
            {row.actorId ? `ID: ${row.actorId.slice(0, 8)}…` : 'Hệ thống'}
          </Text>
        ),
    },
    {
      title: 'Mã thao tác',
      dataIndex: 'resourceId',
      ellipsis: true,
      render: (value: string) => (
        <Tooltip title={value}>
          <Text code style={{ fontSize: 12 }}>
            {value.slice(0, 8)}…
          </Text>
        </Tooltip>
      ),
    },
  ];

  return (
    <div className="page-content">
      <Typography.Paragraph>
        Nhật ký thao tác file. Metadata hiện tại xem ở trang Metadata file; nhật ký này chưa lưu tên
        và đường dẫn trước–sau của từng file.
      </Typography.Paragraph>
      {userFilters.error && (
        <Alert
          type="warning"
          message={userFilters.error}
          action={<Button onClick={userFilters.retry}>Tải lại bộ lọc</Button>}
          style={{ marginBottom: 12 }}
        />
      )}
      {invalidDates && (
        <Alert type="warning" message="Thời điểm kết thúc phải sau thời điểm bắt đầu." />
      )}

      <div
        style={{
          marginBottom: 16,
          display: 'flex',
          gap: 8,
          flexWrap: 'wrap',
          alignItems: 'center',
        }}
      >
        <RangePicker
          showTime
          format="DD/MM/YYYY HH:mm"
          value={dateRange}
          onChange={value => setDateRange(value ? [value[0], value[1]] : [null, null])}
          style={{ width: 340 }}
          placeholder={['Từ ngày', 'Đến ngày']}
        />
        <Select
          allowClear
          aria-label="Loại thao tác"
          placeholder="Loại thao tác"
          style={{ width: 200 }}
          value={actionFilter || undefined}
          onChange={value => setActionFilter(value ?? '')}
          options={AUDIT_ACTION_OPTIONS}
        />
        <Select
          aria-label="Người thực hiện"
          placeholder="Người thực hiện"
          style={{ width: 220 }}
          allowClear
          showSearch
          optionFilterProp="label"
          loading={userFilters.loading}
          value={actor || undefined}
          onChange={value => setActor(value ?? '')}
          options={userFilters.users.map(user => ({
            value: user.id,
            label: user.fullName || user.username,
          }))}
        />
        <Space>
          <Button
            icon={<SearchOutlined />}
            type="primary"
            aria-label="Lọc"
            disabled={invalidDates}
            onClick={search}
          >
            Lọc
          </Button>
          <Button icon={<ReloadOutlined />} aria-label="Đặt lại" onClick={reset}>
            Đặt lại
          </Button>
        </Space>
      </div>

      {error && (
        <Alert
          type="error"
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
          style={{ marginBottom: 12 }}
        />
      )}

      <Table<AuditLogRow>
        rowKey="id"
        loading={loading}
        dataSource={data?.items ?? []}
        columns={columns}
        pagination={{
          current: page,
          pageSize: PAGE_SIZE,
          total: data?.totalCount ?? 0,
          showTotal: total => `${total} sự kiện`,
          onChange: setPage,
          showSizeChanger: false,
        }}
        size="middle"
        scroll={{ x: 700 }}
        locale={{ emptyText: 'Chưa có nhật ký.' }}
      />
    </div>
  );
}
