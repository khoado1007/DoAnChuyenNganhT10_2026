import { useEffect, useRef, useState } from 'react';
import { ReloadOutlined, SaveOutlined } from '@ant-design/icons';
import { Alert, Button, InputNumber, Popconfirm, Space, Table, Tag } from 'antd';
import {
  getReconciliationHistory,
  listProfiles,
  reconcileProfile,
  updateProfileQuota,
} from '../api/quotas';
import PageHeader from '../components/PageHeader';
import { PENDING_STATE_LABELS, STORAGE_BACKEND_LABELS } from '../constants/files';
import { isDemoMode } from '../demo/mode';
import { useAsyncData } from '../hooks/useAsyncData';
import type { AccountQuota, ProfileQuota, ReconciliationAudit } from '../types/quota';
import { getErrorMessage } from '../utils/errors';
import ReconciliationHistoryModal from './ReconciliationHistoryModal';

/** Gom các profile trên nhiều máy về cùng một dòng tài khoản để quản lý quota dùng chung. */
function groupByAccount(rows: ProfileQuota[]): AccountQuota[] {
  const accounts = new Map<string, AccountQuota>();
  for (const profile of rows) {
    const account = accounts.get(profile.username) ?? {
      username: profile.username,
      profiles: [],
      used: 0,
      reserved: 0,
    };
    account.profiles.push(profile);
    account.used += profile.usedFiles;
    account.reserved += profile.reservedFiles ?? 0;
    accounts.set(profile.username, account);
  }
  return [...accounts.values()];
}

/** Trang quản trị hạn mức số lượng file (quota) theo từng tài khoản và đối soát Agent cũ. */
export default function QuotasPage() {
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const [history, setHistory] = useState<ReconciliationAudit[]>([]);
  const [historyTitle, setHistoryTitle] = useState('');

  // Bộ điều khiển hủy và số thứ tự chống ghi đè kết quả lịch sử khi bấm xem liên tiếp.
  const historyControllerRef = useRef<AbortController | null>(null);
  const historySeqRef = useRef(0);

  useEffect(
    () => () => {
      historyControllerRef.current?.abort();
    },
    [],
  );

  const {
    data: rows,
    setData: setRows,
    loading,
    error,
    setError,
    reload,
  } = useAsyncData<ProfileQuota[]>(signal => listProfiles(signal), [], {
    initialData: [],
    fallbackError: 'Không tải được danh sách quota.',
  });

  async function save(row: ProfileQuota) {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await updateProfileQuota(row.profileId, row.maxFiles);
      setNotice(`Đã cập nhật hạn mức quota cho ${row.username}.`);
      reload();
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không lưu được quota.'));
    } finally {
      setBusy(false);
    }
  }

  async function reconcile(row: ProfileQuota) {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await reconcileProfile(row.profileId);
      setNotice('Đối soát hoàn tất. Quota đã được cập nhật theo file hiện có.');
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không thể đối soát quota.'));
    } finally {
      setBusy(false);
      reload();
    }
  }

  async function showHistory(row: ProfileQuota) {
    historyControllerRef.current?.abort();
    const controller = new AbortController();
    historyControllerRef.current = controller;
    const seq = ++historySeqRef.current;

    setBusy(true);
    setError('');
    try {
      const result = await getReconciliationHistory(row.profileId, controller.signal);
      if (controller.signal.aborted || historySeqRef.current !== seq) return;
      setHistory(result);
      setHistoryTitle(`Nhật ký · ${row.username} · ${row.deviceName}`);
    } catch (cause) {
      if (!controller.signal.aborted && historySeqRef.current === seq) {
        setError(getErrorMessage(cause, 'Không tải được nhật ký đối soát.'));
      }
    } finally {
      if (!controller.signal.aborted && historySeqRef.current === seq) {
        setBusy(false);
      }
    }
  }

  function closeHistory() {
    historyControllerRef.current?.abort();
    historyControllerRef.current = null;
    historySeqRef.current += 1;
    setHistoryTitle('');
    setHistory([]);
  }

  const hasLegacyAgent = rows.some(row => row.storageBackend === 'Agent');
  const grouped = groupByAccount(rows);

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="QUẢN TRỊ"
        title="Quota theo tài khoản"
        description="Mặc định mỗi tài khoản được lưu tối đa 10 file trên tất cả máy. File trong thùng rác và phần mềm do Admin thêm được miễn quota."
        actions={
          <Button
            icon={<ReloadOutlined />}
            disabled={busy || loading}
            onClick={() => {
              setError('');
              reload();
            }}
          >
            Làm mới
          </Button>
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
      {notice && (
        <Alert
          type="success"
          showIcon
          closable
          onClose={() => setNotice('')}
          message={notice}
          style={{ marginBottom: 16 }}
        />
      )}
      {hasLegacyAgent && (
        <Alert
          type="info"
          showIcon
          message="Chỉ profile Agent cũ có đối soát và nhật ký: Agent kiểm tra metadata file khi thao tác bị gián đoạn, không xóa hoặc đọc nội dung tài liệu."
          style={{ marginBottom: 16 }}
        />
      )}
      {isDemoMode && hasLegacyAgent && (
        <Alert
          type="warning"
          showIcon
          message="Đối soát và nhật ký không khả dụng trong chế độ minh họa."
          style={{ marginBottom: 16 }}
        />
      )}

      <div className="surface-card">
        <Table<AccountQuota>
          scroll={{ x: 880 }}
          rowKey="username"
          dataSource={grouped}
          loading={loading}
          pagination={{
            pageSize: 10,
            showSizeChanger: false,
            showTotal: total => `${total} tài khoản`,
          }}
          locale={{ emptyText: 'Chưa có profile nào được khởi tạo.' }}
          columns={[
            {
              title: 'Tài khoản',
              dataIndex: 'username',
              width: 160,
              render: (value: string) => <span className="mono-code">{value}</span>,
            },
            {
              title: 'File theo máy',
              render: (_, account) => (
                <Space direction="vertical" size={6}>
                  {account.profiles.map(profile => (
                    <Space key={profile.profileId} wrap size={6}>
                      <strong>{profile.deviceName}</strong>
                      <span className="tabular-nums">· {profile.usedFiles} file</span>
                      <Tag>
                        {profile.storageBackend
                          ? STORAGE_BACKEND_LABELS[profile.storageBackend]
                          : 'Chưa khai báo'}
                      </Tag>
                      {profile.storageBackend === 'Agent' && (
                        <>
                          {profile.pendingState && (
                            <Tag color="orange">
                              {PENDING_STATE_LABELS[profile.pendingState] ?? 'Đang xử lý'}
                            </Tag>
                          )}
                          <Popconfirm
                            title={`Đối soát file trên ${profile.deviceName}?`}
                            okText="Yêu cầu đối soát"
                            cancelText="Hủy"
                            onConfirm={() => void reconcile(profile)}
                            disabled={busy || loading || isDemoMode || !profile.pendingState}
                          >
                            <Button
                              size="small"
                              disabled={busy || loading || isDemoMode || !profile.pendingState}
                            >
                              Đối soát
                            </Button>
                          </Popconfirm>
                          <Button
                            size="small"
                            disabled={busy || loading || isDemoMode}
                            onClick={() => void showHistory(profile)}
                          >
                            Nhật ký
                          </Button>
                        </>
                      )}
                    </Space>
                  ))}
                </Space>
              ),
            },
            {
              title: 'Đã dùng',
              dataIndex: 'used',
              width: 100,
              align: 'right',
              render: (value: number) => <strong className="tabular-nums">{value}</strong>,
            },
            {
              title: 'Giữ chỗ',
              dataIndex: 'reserved',
              width: 100,
              align: 'right',
              render: (value: number) => <span className="tabular-nums">{value}</span>,
            },
            {
              title: 'Giới hạn tài khoản',
              width: 160,
              render: (_, account) => (
                <InputNumber
                  aria-label={`Quota ${account.username}`}
                  min={0}
                  max={10000}
                  precision={0}
                  value={account.profiles[0].maxFiles}
                  disabled={busy || loading}
                  onChange={value => {
                    if (value !== null) {
                      setRows(previous =>
                        previous.map(item =>
                          item.username === account.username ? { ...item, maxFiles: value } : item,
                        ),
                      );
                    }
                  }}
                />
              ),
            },
            {
              title: 'Thao tác',
              width: 130,
              align: 'right',
              render: (_, account) => (
                <Button
                  size="small"
                  type="primary"
                  ghost
                  icon={<SaveOutlined />}
                  disabled={busy || loading}
                  onClick={() => void save(account.profiles[0])}
                >
                  Lưu quota
                </Button>
              ),
            },
          ]}
        />
      </div>

      <ReconciliationHistoryModal title={historyTitle} rows={history} onClose={closeHistory} />
    </main>
  );
}
