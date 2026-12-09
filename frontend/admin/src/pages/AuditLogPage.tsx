import { useState } from 'react';
import { DownloadOutlined, ReloadOutlined, SearchOutlined } from '@ant-design/icons';
import { Alert, Button, DatePicker, Select, Space, Table, Tag, Tooltip, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import type { Dayjs } from 'dayjs';
import { listAuditLogs } from '../api/audit';
import PageHeader from '../components/PageHeader';
import {
  AUDIT_ACTION_COLORS,
  AUDIT_ACTION_LABELS,
  AUDIT_ACTION_OPTIONS,
} from '../constants/audit';
import { useAdminUsers } from '../hooks/useAdminUsers';
import { useAsyncData } from '../hooks/useAsyncData';
import { useCsvExport } from '../hooks/useCsvExport';
import type { PagedResult } from '../types/api';
import type { AuditLogRow } from '../types/file';
import type { CsvColumn } from '../utils/csvExport';
import { formatDateTime } from '../utils/format';

const { RangePicker } = DatePicker;
const { Text } = Typography;

const PAGE_SIZE = 50;
const EMPTY_APPLIED = { from: '', to: '', action: '', actor: '' };

const AUDIT_CSV_COLUMNS: readonly CsvColumn<AuditLogRow>[] = [
  { header: 'Thời gian', value: row => formatDateTime(row.createdAt) },
  { header: 'Thao tác', value: row => AUDIT_ACTION_LABELS[row.action] ?? row.action },
  {
    header: 'Người thực hiện',
    value: row => row.actorName ?? (row.actorId ? `ID: ${row.actorId}` : 'Hệ thống'),
  },
  { header: 'Đối tượng liên quan', value: row => row.targetLabel ?? '' },
  { header: 'Chi tiết', value: row => row.details ?? '' },
  { header: 'Mã thao tác', value: row => row.resourceId },
];

/** Trang tra cứu nhật ký kiểm toán tập trung (file, khóa máy và thao tác quản trị) kèm xuất CSV. */
export default function AuditLogPage() {
  const [page, setPage] = useState(1);
  const [dateRange, setDateRange] = useState<[Dayjs | null, Dayjs | null]>([null, null]);
  const [actionFilter, setActionFilter] = useState('');
  const [actor, setActor] = useState('');
  const [applied, setApplied] = useState(EMPTY_APPLIED);

  const userFilters = useAdminUsers();
  const { exporting, exportCsv } = useCsvExport();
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

  function handleExport() {
    void exportCsv({
      filenamePrefix: 'nhat-ky-kiem-toan',
      columns: AUDIT_CSV_COLUMNS,
      fetchPage: (nextPage, pageSize) =>
        listAuditLogs({
          page: nextPage,
          pageSize,
          from: applied.from || undefined,
          to: applied.to || undefined,
          action: applied.action || undefined,
          actorId: applied.actor || undefined,
        }),
    });
  }

  const columns: ColumnsType<AuditLogRow> = [
    {
      title: 'Thời gian',
      dataIndex: 'createdAt',
      width: 175,
      render: (value: string) => <span className="tabular-nums">{formatDateTime(value)}</span>,
    },
    {
      title: 'Thao tác',
      dataIndex: 'action',
      width: 195,
      render: (value: string) => (
        <Tag color={AUDIT_ACTION_COLORS[value] ?? 'default'}>
          {AUDIT_ACTION_LABELS[value] ?? value}
        </Tag>
      ),
    },
    {
      title: 'Người thực hiện',
      dataIndex: 'actorName',
      width: 175,
      render: (value: string | null, row) =>
        value ? (
          <strong>{value}</strong>
        ) : (
          <Text type="secondary">
            {row.actorId ? `ID: ${row.actorId.slice(0, 8)}…` : 'Hệ thống'}
          </Text>
        ),
    },
    {
      title: 'Đối tượng & Chi tiết',
      key: 'target',
      render: (_, row) =>
        row.targetLabel || row.details ? (
          <div className="audit-target-cell">
            {row.targetLabel && <strong>{row.targetLabel}</strong>}
            {row.details && <small>{row.details}</small>}
          </div>
        ) : (
          <Text type="secondary">—</Text>
        ),
    },
    {
      title: 'Mã thao tác',
      dataIndex: 'resourceId',
      width: 120,
      render: (value: string) => (
        <Tooltip title={value}>
          <span className="mono-code">{value.slice(0, 8)}…</span>
        </Tooltip>
      ),
    },
  ];

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="QUẢN TRỊ"
        title="Nhật ký kiểm toán"
        description="Lịch sử tập trung các sự kiện thao tác file, khóa/mở khóa máy, bàn giao thiết bị, quản trị tài khoản và quota."
        actions={
          <Space wrap>
            <Button
              icon={<DownloadOutlined />}
              loading={exporting}
              disabled={loading || invalidDates}
              onClick={handleExport}
            >
              Xuất CSV
            </Button>
            <Button icon={<ReloadOutlined />} loading={loading} onClick={reload}>
              Làm mới
            </Button>
          </Space>
        }
      />

      {userFilters.error && (
        <Alert
          type="warning"
          showIcon
          message={userFilters.error}
          action={<Button onClick={userFilters.retry}>Tải lại bộ lọc</Button>}
          style={{ marginBottom: 16 }}
        />
      )}
      {invalidDates && (
        <Alert
          type="warning"
          showIcon
          message="Thời điểm kết thúc phải sau thời điểm bắt đầu."
          style={{ marginBottom: 16 }}
        />
      )}
      {error && (
        <Alert
          type="error"
          showIcon
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
          style={{ marginBottom: 16 }}
        />
      )}

      <div className="surface-card">
        <div className="filter-toolbar">
          <RangePicker
            showTime
            format="DD/MM/YYYY HH:mm"
            value={dateRange}
            onChange={value => setDateRange(value ? [value[0], value[1]] : [null, null])}
            style={{ width: 320, maxWidth: '100%' }}
            placeholder={['Từ ngày', 'Đến ngày']}
          />
          <Select
            allowClear
            aria-label="Loại thao tác"
            placeholder="Loại thao tác"
            style={{ width: 210 }}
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
          scroll={{ x: 860 }}
          locale={{ emptyText: 'Chưa có nhật ký phù hợp.' }}
        />
      </div>
    </main>
  );
}
