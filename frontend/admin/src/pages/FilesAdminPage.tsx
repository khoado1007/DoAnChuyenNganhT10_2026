import { useState } from 'react';
import { ReloadOutlined, SearchOutlined } from '@ant-design/icons';
import { Alert, Button, Select, Space, Table, Tag, Tooltip, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { listAdminFiles } from '../api/files';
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
    { title: 'Loại', dataIndex: 'extension', width: 90 },
    {
      title: 'Tên file',
      dataIndex: 'name',
      ellipsis: true,
      render: (value: string, row) => (
        <Tooltip title={`${row.folder}/${value}`}>
          <Text>{value}</Text>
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
      width: 100,
      align: 'right',
      render: (value: number) => <Text style={{ fontSize: 13 }}>{formatBytes(value)}</Text>,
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
      width: 160,
      render: (value: string | null, row) =>
        value ?? <Text type="secondary">{row.assetId.slice(0, 8)}…</Text>,
    },
    {
      title: 'Kho',
      dataIndex: 'storageBackend',
      width: 90,
      render: (value: string) => (
        <Tag color={STORAGE_BACKEND_COLORS[value] ?? 'purple'}>{value}</Tag>
      ),
    },
  ];

  return (
    <div className="page-content">
      <Typography.Paragraph>
        Thông tin file hiện tại · chỉ đọc metadata, không mở nội dung cá nhân.
      </Typography.Paragraph>
      {filterError && (
        <Alert
          type="warning"
          showIcon
          message={filterError}
          action={<Button onClick={retryFilters}>Tải lại bộ lọc</Button>}
          style={{ marginBottom: 12 }}
        />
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
          style={{ width: 180 }}
          value={assetFilter || undefined}
          onChange={value => setAssetFilter(value ?? '')}
          options={assetFilters.assets.map(asset => ({ value: asset.id, label: asset.name }))}
          optionFilterProp="label"
        />
        <Select
          allowClear
          aria-label="Thư mục"
          placeholder="Thư mục"
          style={{ width: 140 }}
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

      {error && (
        <Alert
          type="error"
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
          style={{ marginBottom: 12 }}
        />
      )}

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
        locale={{ emptyText: 'Chưa có file nào.' }}
      />
      <div style={{ marginTop: 8 }}>
        <Text type="secondary" style={{ fontSize: 12 }}>
          * Chỉ hiển thị tên, thư mục, dung lượng, chủ sở hữu và máy. Admin không xem được nội dung
          file.
        </Text>
      </div>
    </div>
  );
}
