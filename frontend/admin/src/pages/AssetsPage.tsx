import { useState } from 'react';
import {
  AppstoreAddOutlined,
  DownloadOutlined,
  EditOutlined,
  HistoryOutlined,
  LockOutlined,
  MoreOutlined,
  PlusOutlined,
  ReloadOutlined,
  SettingOutlined,
  UnlockOutlined,
} from '@ant-design/icons';
import { Alert, Button, Dropdown, Input, Select, Space, Table } from 'antd';
import type { MenuProps } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { createAsset, searchAssets, updateAsset } from '../api/assets';
import PageHeader from '../components/PageHeader';
import { AssetStatusTag, LockStateTag } from '../components/StatusTags';
import {
  ASSET_STATUS_LABELS,
  ASSET_STATUS_OPTIONS,
  ASSET_TYPE_LABELS,
  LOCK_STATE_TAGS,
  isSimulatableAssetType,
} from '../constants/assets';
import { isDemoMode } from '../demo/mode';
import { useAsyncData } from '../hooks/useAsyncData';
import { useCsvExport } from '../hooks/useCsvExport';
import type { PagedResult } from '../types/api';
import type { AssetResponse, AssetStatus, AssetType } from '../types/asset';
import type { CsvColumn } from '../utils/csvExport';
import { getErrorMessage } from '../utils/errors';
import AssetFormModal, { type AssetFormValues } from './AssetFormModal';
import AssignmentModal from './AssignmentModal';
import BulkSoftwareModal from './BulkSoftwareModal';
import MachineLockModal from './MachineLockModal';
import SpecificationModal from './SpecificationModal';

const ASSET_CSV_COLUMNS: readonly CsvColumn<AssetResponse>[] = [
  { header: 'Mã tài sản', value: row => row.assetCode },
  { header: 'Tên thiết bị', value: row => row.name },
  { header: 'Loại', value: row => ASSET_TYPE_LABELS[row.type] ?? row.type },
  { header: 'Serial', value: row => row.serialNumber ?? '' },
  { header: 'Hãng sản xuất', value: row => row.manufacturer ?? '' },
  { header: 'Model', value: row => row.model ?? '' },
  { header: 'Vị trí', value: row => row.location ?? '' },
  { header: 'Vòng đời', value: row => ASSET_STATUS_LABELS[row.status] ?? row.status },
  {
    header: 'Khóa bảo mật',
    value: row =>
      isSimulatableAssetType(row.type)
        ? (row.lockState ? LOCK_STATE_TAGS[row.lockState]?.label : LOCK_STATE_TAGS.Unlocked.label)
        : 'Không áp dụng',
  },
];

/** Quản lý danh mục tài sản, tìm kiếm, cập nhật, cấu hình mô phỏng, bàn giao và khóa máy. */
export default function AssetsPage() {
  const { exporting, exportCsv } = useCsvExport();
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
    {
      title: 'Mã tài sản',
      dataIndex: 'assetCode',
      width: 135,
      render: (value: string) => <span className="mono-code">{value}</span>,
    },
    {
      title: 'Tên thiết bị',
      dataIndex: 'name',
      width: 200,
      render: (value: string, row) => (
        <button type="button" className="table-link" onClick={() => openForm(row)}>
          {value}
        </button>
      ),
    },
    {
      title: 'Loại',
      dataIndex: 'type',
      width: 140,
      render: (value: AssetType) => ASSET_TYPE_LABELS[value],
    },
    {
      title: 'Serial',
      dataIndex: 'serialNumber',
      width: 140,
      render: (value: string | null) =>
        value ? <span className="mono-code">{value}</span> : '—',
    },
    {
      title: 'Vị trí',
      dataIndex: 'location',
      width: 185,
      render: (value: string | null) => value || '—',
    },
    {
      title: 'Vòng đời',
      dataIndex: 'status',
      width: 135,
      render: (value: AssetStatus) => <AssetStatusTag status={value} />,
    },
    {
      title: 'Khóa máy',
      key: 'lockState',
      width: 120,
      render: (_, row) =>
        isSimulatableAssetType(row.type) ? <LockStateTag state={row.lockState} /> : '—',
    },
    {
      title: 'Thao tác',
      key: 'actions',
      width: 135,
      align: 'right',
      render: (_, row) => {
        const simulatable = isSimulatableAssetType(row.type);
        const isLocked = Boolean(row.lockState && row.lockState !== 'Unlocked');
        const menuItems: MenuProps['items'] = [
          {
            key: 'edit',
            label: 'Chỉnh sửa thông tin',
            icon: <EditOutlined />,
            onClick: () => openForm(row),
          },
          ...(simulatable
            ? [
                {
                  key: 'spec',
                  label: 'Cấu hình mô phỏng',
                  icon: <SettingOutlined />,
                  onClick: () => setSpecAssetId(row.id),
                },
              ]
            : []),
          {
            key: 'allocation',
            label: 'Bàn giao / lịch sử',
            icon: <HistoryOutlined />,
            onClick: () => setAllocation(row),
          },
          ...(simulatable
            ? [
                { type: 'divider' as const },
                {
                  key: 'lock',
                  label: isLocked ? 'Mở khóa máy' : 'Khóa máy bảo mật',
                  icon: isLocked ? <UnlockOutlined /> : <LockOutlined />,
                  danger: !isLocked,
                  onClick: () => setLockingAsset(row),
                },
              ]
            : []),
        ];

        return (
          <Space size={6}>
            <Button size="small" onClick={() => openForm(row)}>
              Chi tiết
            </Button>
            <Dropdown menu={{ items: menuItems }} trigger={['click']} placement="bottomRight">
              <Button
                size="small"
                icon={<MoreOutlined />}
                aria-label={`Thao tác khác cho ${row.assetCode}`}
              />
            </Dropdown>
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
      <PageHeader
        eyebrow="QUẢN LÝ TÀI SẢN"
        title="Tài sản"
        description={`Danh mục thiết bị, cấu hình mô phỏng, bàn giao và khóa bảo mật · ${
          isDemoMode ? 'Dữ liệu minh họa' : 'Dữ liệu máy chủ'
        }`}
        actions={
          <Space wrap>
            <Button
              icon={<DownloadOutlined />}
              loading={exporting}
              disabled={loading}
              onClick={() =>
                void exportCsv({
                  filenamePrefix: 'danh-muc-tai-san',
                  columns: ASSET_CSV_COLUMNS,
                  fetchPage: (nextPage, pageSize) =>
                    searchAssets({ page: nextPage, pageSize, search, status }),
                })
              }
            >
              Xuất CSV
            </Button>
            <Button icon={<AppstoreAddOutlined />} onClick={() => setBulkSoftwareOpen(true)}>
              Thêm phần mềm hàng loạt
            </Button>
            <Button type="primary" icon={<PlusOutlined />} onClick={() => openForm(null)}>
              Thêm tài sản
            </Button>
          </Space>
        }
      />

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
          <Input.Search
            aria-label="Tìm tài sản"
            placeholder="Tìm theo mã, tên hoặc serial…"
            maxLength={100}
            allowClear
            style={{ width: 260 }}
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
          <Button icon={<ReloadOutlined />} onClick={reload}>
            Làm mới
          </Button>
        </div>

        <Table<AssetResponse>
          columns={columns}
          rowKey="id"
          dataSource={data?.items ?? []}
          loading={loading}
          scroll={{ x: 960 }}
          pagination={{
            current: page,
            pageSize: 10,
            total: data?.totalCount ?? 0,
            showSizeChanger: false,
            showTotal: total => `${total} tài sản`,
            onChange: setPage,
          }}
          locale={{ emptyText: 'Chưa có tài sản phù hợp.' }}
        />
      </div>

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
