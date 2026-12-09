import { useState } from 'react';
import { ReloadOutlined, SearchOutlined } from '@ant-design/icons';
import { Alert, Button, Select, Space, Table, Tag, Tooltip, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { listAdminFiles } from '../api/files';
import PageHeader from '../components/PageHeader';
import { FOLDER_COLORS, FOLDER_OPTIONS, STORAGE_BACKEND_COLORS } from '../constants/files';
import { useAdminAssets } from '../hooks/useAdminAssets';
import { useAdminUsers } from '../hooks/useAdminUsers';
import { useAsyncData } from '../hooks/useAsyncData';
import type { PagedResult } from '../types/api';
import type { AdminFile } from '../types/file';
import { formatBytes } from '../utils/format';

const { Text } = Typography;

const PAGE_SIZE = 50;
const EMPTY_APPLIED = { user: '', asset: '', folder: '' };

/** Trang xem metadata file (chỉ đọc) của toàn bộ profile dành cho quản trị viên. */
export default function FilesAdminPage() {
  const [page, setPage] = useState(1);
  const [userFilter, setUserFilter] = useState('');
  const [assetFilter, setAssetFilter] = useState('');
  const [folderFilter, setFolderFilter] = useState('');
  const [applied, setApplied] = useState(EMPTY_APPLIED);

  const userFilters = useAdminUsers();
  const assetFilters = useAdminAssets();
  const filterError = userFilters.error || assetFilters.error;

  const { data, loading, error, reload } = useAsyncData<PagedResult<AdminFile> | null>(
    signal =>
      listAdminFiles(
        {
          page,
          pageSize: PAGE_SIZE,
          userId: applied.user || undefined,
          assetId: applied.asset || undefined,
          folder: applied.folder || undefined,
        },
        signal,
      ),
    [page, applied],
    {
      initialData: null,
      resetOnLoad: true,
      fallbackError: 'Không tải được danh sách metadata file.',
    },
  );

  function retryFilters() {
    if (userFilters.error) userFilters.retry();
    if (assetFilters.error) assetFilters.retry();
  }

  function search() {
    setApplied({ user: userFilter, asset: assetFilter, folder: folderFilter });
    setPage(1);
    reload();
  }

  function reset() {
    setUserFilter('');
    setAssetFilter('');
    setFolderFilter('');
    setApplied(EMPTY_APPLIED);
    setPage(1);
    reload();
  }

  const columns: ColumnsType<AdminFile> = [
    {
      title: 'Loại',
      dataIndex: 'extension',
      width: 90,
      render: (value: string) => <Tag>{value}</Tag>,
    },
    {
      title: 'Tên file',
      dataIndex: 'name',
      ellipsis: true,
      render: (value: string, row) => (
        <Tooltip title={`${row.folder}/${value}`}>
          <strong>{value}</strong>
        </Tooltip>
      ),
    },
    {
      title: 'Thư mục',
      dataIndex: 'folder',
      width: 120,
      render: (value: string) => <Tag color={FOLDER_COLORS[value] ?? 'default'}>{value}</Tag>,
    },
    {
      title: 'Dung lượng',
      dataIndex: 'sizeBytes',
      width: 110,
      align: 'right',
      render: (value: number) => <span className="tabular-nums">{formatBytes(value)}</span>,
    },
    {
      title: 'Tài khoản',
      dataIndex: 'userName',
      width: 180,
      render: (value: string | null, row) =>
        value ?? <Text type="secondary">{row.userId.slice(0, 8)}…</Text>,
    },
    {
      title: 'Máy',
      dataIndex: 'assetName',
      width: 170,
      render: (value: string | null, row) =>
        value ?? <Text type="secondary">{row.assetId.slice(0, 8)}…</Text>,
    },
    {
      title: 'Kho',
      dataIndex: 'storageBackend',
      width: 100,
      render: (value: string) => (
        <Tag color={STORAGE_BACKEND_COLORS[value] ?? 'purple'}>{value}</Tag>
      ),
    },
  ];

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="QUẢN TRỊ"
        title="Metadata file"
        description="Theo dõi tên, thư mục, dung lượng, chủ sở hữu và máy lưu trữ. Quản trị viên không đọc được nội dung file cá nhân."
        actions={
          <Button icon={<ReloadOutlined />} loading={loading} onClick={reload}>
            Làm mới
          </Button>
        }
      />

      {filterError && (
        <Alert
          type="warning"
          showIcon
          message={filterError}
          action={<Button onClick={retryFilters}>Tải lại bộ lọc</Button>}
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
          <Select
            allowClear
            showSearch
            aria-label="Lọc theo tài khoản"
            loading={userFilters.loading}
            placeholder="Lọc theo tài khoản"
            style={{ width: 220 }}
            value={userFilter || undefined}
            onChange={value => setUserFilter(value ?? '')}
            options={userFilters.users.map(user => ({
              value: user.id,
              label: user.fullName || user.username,
            }))}
            optionFilterProp="label"
          />
          <Select
            allowClear
            showSearch
            aria-label="Lọc theo máy"
            loading={assetFilters.loading}
            placeholder="Lọc theo máy"
            style={{ width: 200 }}
            value={assetFilter || undefined}
            onChange={value => setAssetFilter(value ?? '')}
            options={assetFilters.assets.map(asset => ({ value: asset.id, label: asset.name }))}
            optionFilterProp="label"
          />
          <Select
            allowClear
            aria-label="Thư mục"
            placeholder="Thư mục"
            style={{ width: 150 }}
            value={folderFilter || undefined}
            onChange={value => setFolderFilter(value ?? '')}
            options={FOLDER_OPTIONS}
          />
          <Space>
            <Button icon={<SearchOutlined />} type="primary" aria-label="Lọc" onClick={search}>
              Lọc
            </Button>
            <Button icon={<ReloadOutlined />} aria-label="Đặt lại" onClick={reset}>
              Đặt lại
            </Button>
          </Space>
        </div>

        <Table<AdminFile>
          rowKey="id"
          loading={loading}
          dataSource={data?.items ?? []}
          columns={columns}
          pagination={{
            current: page,
            pageSize: PAGE_SIZE,
            total: data?.totalCount ?? 0,
            showTotal: total => `${total} file`,
            onChange: setPage,
            showSizeChanger: false,
          }}
          size="middle"
          scroll={{ x: 800 }}
          locale={{ emptyText: 'Chưa có file nào phù hợp.' }}
        />
        <p className="table-note">
          Chỉ hiển thị thông tin metadata phục vụ kiểm soát dung lượng và bảo mật; nội dung tài liệu
          thuộc quyền riêng tư của người sở hữu.
        </p>
      </div>
    </main>
  );
}
