import { useState } from 'react';
import { Alert, Button, Input, Select, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { createAsset, searchAssets, updateAsset } from '../api/assets';
import { LockStateTag } from '../components/StatusTags';
import {
  ASSET_STATUS_LABELS,
  ASSET_STATUS_OPTIONS,
  ASSET_TYPE_LABELS,
  isSimulatableAssetType,
} from '../constants/assets';
import { isDemoMode } from '../demo/mode';
import { useAsyncData } from '../hooks/useAsyncData';
import type { PagedResult } from '../types/api';
import type { AssetResponse, AssetStatus, AssetType } from '../types/asset';
import { getErrorMessage } from '../utils/errors';
import AssetFormModal, { type AssetFormValues } from './AssetFormModal';
import AssignmentModal from './AssignmentModal';
import BulkSoftwareModal from './BulkSoftwareModal';
import MachineLockModal from './MachineLockModal';
import SpecificationModal from './SpecificationModal';

/** Quản lý danh mục tài sản, tìm kiếm, cập nhật, cấu hình mô phỏng, bàn giao và khóa máy. */
export default function AssetsPage() {
  const [specAssetId, setSpecAssetId] = useState<string | null>(null);
  const [allocation, setAllocation] = useState<AssetResponse | null>(null);
  const [lockingAsset, setLockingAsset] = useState<AssetResponse | null>(null);
  const [bulkSoftwareOpen, setBulkSoftwareOpen] = useState(false);

  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<AssetStatus | undefined>();

  const [modalError, setModalError] = useState('');
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState<AssetResponse | null>(null);
  const [saving, setSaving] = useState(false);

  const { data, loading, error, reload } = useAsyncData<PagedResult<AssetResponse> | null>(
    signal => searchAssets({ page, pageSize: 10, search, status }, signal),
    [page, search, status],
    {
      initialData: null,
      fallbackError: 'Không tải được tài sản.',
    },
  );

  function openForm(row: AssetResponse | null) {
    setEditing(row);
    setModalError('');
    setFormOpen(true);
  }

  async function save(values: AssetFormValues): Promise<boolean> {
    setSaving(true);
    setModalError('');
    try {
      const {
        name,
        type,
        serialNumber = '',
        manufacturer = '',
        model = '',
        location = '',
        notes = '',
      } = values;
      const details = { name, type, serialNumber, manufacturer, model, location, notes };
      if (editing) {
        await updateAsset(editing.id, { ...details, status: values.status });
      } else {
        await createAsset({ ...details, assetCode: values.assetCode });
      }
      setFormOpen(false);
      reload();
      return true;
    } catch (cause) {
      setModalError(getErrorMessage(cause, 'Không lưu được tài sản.'));
      return false;
    } finally {
      setSaving(false);
    }
  }

  const columns: ColumnsType<AssetResponse> = [
    { title: 'Mã tài sản', dataIndex: 'assetCode' },
    { title: 'Tên thiết bị', dataIndex: 'name' },
    {
      title: 'Loại',
      dataIndex: 'type',
      render: (value: AssetType) => ASSET_TYPE_LABELS[value],
    },
    { title: 'Serial', dataIndex: 'serialNumber' },
    { title: 'Vị trí', dataIndex: 'location' },
    {
      title: 'Vòng đời',
      dataIndex: 'status',
      render: (value: AssetStatus) => <Tag>{ASSET_STATUS_LABELS[value]}</Tag>,
    },
    {
      title: 'Khóa máy',
      key: 'lockState',
      render: (_, row) =>
        isSimulatableAssetType(row.type) ? <LockStateTag state={row.lockState} /> : '—',
    },
    {
      title: 'Thao tác',
      key: 'actions',
      render: (_, row) => {
        const simulatable = isSimulatableAssetType(row.type);
        const isLocked = Boolean(row.lockState && row.lockState !== 'Unlocked');
        return (
          <Space wrap>
            <Button onClick={() => openForm(row)}>Chi tiết / sửa</Button>
            {simulatable && (
              <Button onClick={() => setSpecAssetId(row.id)}>Cấu hình mô phỏng</Button>
            )}
            <Button onClick={() => setAllocation(row)}>Bàn giao / lịch sử</Button>
            {simulatable && (
              <Button danger={!isLocked} onClick={() => setLockingAsset(row)}>
                {isLocked ? 'Mở khóa máy' : 'Khóa máy'}
              </Button>
            )}
          </Space>
        );
      },
    },
  ];

  const activeAllocation = allocation
    ? data?.items.find(row => row.id === allocation.id) ?? allocation
    : null;
  const activeLocking = lockingAsset
    ? data?.items.find(row => row.id === lockingAsset.id) ?? lockingAsset
    : null;

  return (
    <main className="page-content">
      <div className="page-heading">
        <div>
          <Typography.Title level={1}>Tài sản</Typography.Title>
          <Typography.Text>
            Danh mục thiết bị · {isDemoMode ? 'Dữ liệu demo' : 'Dữ liệu từ máy chủ'}
          </Typography.Text>
        </div>
        <Space wrap>
          <Button onClick={() => setBulkSoftwareOpen(true)}>Thêm phần mềm hàng loạt</Button>
          <Button type="primary" onClick={() => openForm(null)}>
            Thêm tài sản
          </Button>
        </Space>
      </div>

      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 16 }} />}

      <Space wrap style={{ marginBottom: 16 }}>
        <Input.Search
          aria-label="Tìm tài sản"
          placeholder="Mã, tên, serial"
          maxLength={100}
          allowClear
          onSearch={value => {
            setSearch(value);
            setPage(1);
          }}
        />
        <Select
          aria-label="Lọc vòng đời"
          placeholder="Tất cả vòng đời"
          allowClear
          style={{ minWidth: 190 }}
          options={ASSET_STATUS_OPTIONS}
          value={status}
          onChange={value => {
            setStatus(value);
            setPage(1);
          }}
        />
        <Button onClick={reload}>Làm mới</Button>
      </Space>

      <Table<AssetResponse>
        columns={columns}
        rowKey="id"
        dataSource={data?.items ?? []}
        loading={loading}
        scroll={{ x: 950 }}
        pagination={{
          current: page,
          pageSize: 10,
          total: data?.totalCount ?? 0,
          showSizeChanger: false,
          onChange: setPage,
        }}
        locale={{ emptyText: 'Chưa có tài sản phù hợp' }}
      />

      {specAssetId && (
        <SpecificationModal assetId={specAssetId} onClose={() => setSpecAssetId(null)} />
      )}
      {bulkSoftwareOpen && <BulkSoftwareModal onClose={() => setBulkSoftwareOpen(false)} />}
      {activeAllocation && (
        <AssignmentModal
          asset={activeAllocation}
          onClose={() => setAllocation(null)}
          onChanged={reload}
        />
      )}
      {activeLocking && (
        <MachineLockModal
          asset={activeLocking}
          onClose={() => setLockingAsset(null)}
          onChanged={reload}
        />
      )}

      <AssetFormModal
        open={formOpen}
        editing={editing}
        saving={saving}
        error={modalError}
        onCancel={() => setFormOpen(false)}
        onSubmit={save}
      />
    </main>
  );
}
