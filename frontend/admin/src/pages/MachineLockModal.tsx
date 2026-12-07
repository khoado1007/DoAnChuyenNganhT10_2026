import { useEffect, useState } from 'react';
import { LockOutlined, UnlockOutlined } from '@ant-design/icons';
import { Alert, Button, Descriptions, Form, Input, Modal, Space, Spin } from 'antd';
import { getMachineLockStatus, lockMachine, unlockMachine } from '../api/machines';
import { LockStateTag } from '../components/StatusTags';
import type { AssetResponse, MachineLockResponse } from '../types/asset';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';

/** Thông tin tài sản tối thiểu cần cho modal khóa / mở khóa bảo mật (ISP). */
export type LockableAssetSummary = Pick<AssetResponse, 'id' | 'assetCode' | 'name' | 'lockState'>;

/** Props cho modal quản lý trạng thái khóa bảo mật và mã hóa AES-256-GCM của máy. */
export interface MachineLockModalProps {
  asset: LockableAssetSummary;
  onClose: () => void;
  onChanged: () => void;
}

/**
 * Hộp thoại khóa / mở khóa máy trạm (mã hóa hai chiều AES-256-GCM toàn bộ file nhân viên).
 * Tách riêng `loadError` và `actionError` để lỗi khi khóa/mở khóa không bị xóa mất
 * khi effect tải lại trạng thái mới nhất từ máy chủ.
 */
export default function MachineLockModal({ asset, onClose, onChanged }: MachineLockModalProps) {
  const [info, setInfo] = useState<MachineLockResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [loadError, setLoadError] = useState('');
  const [actionError, setActionError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const [form] = Form.useForm<{ reason?: string }>();

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setLoadError('');
    getMachineLockStatus(asset.id, controller.signal)
      .then(data => {
        if (!controller.signal.aborted) {
          setInfo(data);
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setLoadError(getErrorMessage(cause, 'Không tải được trạng thái khóa máy.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });
    return () => controller.abort();
  }, [asset.id, attempt]);

  async function handleLock(values: { reason?: string }) {
    if (submitting) return;
    setSubmitting(true);
    setActionError('');
    try {
      await lockMachine(asset.id, values.reason?.trim() || null);
      onChanged();
      onClose();
    } catch (cause) {
      // Giữ nguyên `actionError` đồng thời tải lại trạng thái phòng trường hợp máy chuyển sang `Locking`.
      setActionError(getErrorMessage(cause, 'Không khóa được máy.'));
      setAttempt(value => value + 1);
    } finally {
      setSubmitting(false);
    }
  }

  async function handleUnlock() {
    if (submitting) return;
    setSubmitting(true);
    setActionError('');
    try {
      await unlockMachine(asset.id);
      onChanged();
      onClose();
    } catch (cause) {
      // Giữ nguyên `actionError` đồng thời tải lại trạng thái phòng trường hợp máy chuyển sang `Unlocking`.
      setActionError(getErrorMessage(cause, 'Không mở khóa được máy.'));
      setAttempt(value => value + 1);
    } finally {
      setSubmitting(false);
    }
  }

  const state = info?.lockState ?? asset.lockState ?? 'Unlocked';
  const visibleError = actionError || loadError;

  return (
    <Modal
      title={`Bảo mật khóa máy · ${asset.assetCode} (${asset.name})`}
      open
      footer={null}
      destroyOnHidden
      closable={!submitting}
      maskClosable={!submitting}
      keyboard={!submitting}
      onCancel={modalCloseGuard(submitting, onClose)}
    >
      {visibleError && (
        <Alert type="error" showIcon message={visibleError} style={{ marginBottom: 12 }} />
      )}
      {loading && !info ? (
        <Spin aria-label="Đang tải trạng thái khóa" />
      ) : (
        info && (
          <>
            <Descriptions
              bordered
              size="small"
              column={1}
              style={{ marginBottom: 16 }}
              items={[
                {
                  key: 'state',
                  label: 'Trạng thái hiện tại',
                  children: <LockStateTag state={state} detailed />,
                },
                ...(info.locked
                  ? [
                      {
                        key: 'at',
                        label: 'Thời điểm khóa',
                        children: info.lockedAt
                          ? new Date(info.lockedAt).toLocaleString('vi-VN')
                          : '—',
                      },
                      {
                        key: 'by',
                        label: 'Người thực hiện',
                        children: info.lockedByName || 'Quản trị viên',
                      },
                      {
                        key: 'reason',
                        label: 'Lý do khóa',
                        children: info.reason || 'Không ghi lý do',
                      },
                      {
                        key: 'files',
                        label: 'File nhân viên đã mã hóa',
                        children: `${info.encryptedFiles} file`,
                      },
                    ]
                  : []),
              ]}
            />

            {state === 'Unlocked' && (
              <>
                <Alert
                  type="warning"
                  showIcon
                  style={{ marginBottom: 16 }}
                  message="Phòng thủ khi nghi lộ tài khoản hoặc ID máy"
                  description="Khóa máy sẽ kết thúc ngay mọi phiên nhân viên trên máy này, chặn nhân viên đăng nhập lại và mã hóa hai chiều (AES-256-GCM) toàn bộ nội dung file của nhân viên trên máy. Tài khoản Quản trị viên và Kỹ thuật viên vẫn đăng nhập được vào profile riêng."
                />
                <Form
                  form={form}
                  layout="vertical"
                  onFinish={values => void handleLock(values)}
                  disabled={submitting}
                >
                  <Form.Item name="reason" label="Lý do khóa máy (tùy chọn)">
                    <Input.TextArea
                      maxLength={500}
                      rows={3}
                      placeholder="Ví dụ: Nghi ngờ lộ thông tin đăng nhập / ID máy, tạm khóa kiểm tra bảo mật…"
                    />
                  </Form.Item>
                  <Space>
                    <Button
                      type="primary"
                      danger
                      htmlType="submit"
                      loading={submitting}
                      icon={<LockOutlined />}
                    >
                      Khóa máy &amp; mã hóa dữ liệu
                    </Button>
                    <Button disabled={submitting} onClick={onClose}>
                      Hủy
                    </Button>
                  </Space>
                </Form>
              </>
            )}

            {state === 'Locked' && (
              <>
                <Alert
                  type="info"
                  showIcon
                  style={{ marginBottom: 16 }}
                  message="Mở khóa máy"
                  description="Hệ thống sẽ giải mã toàn bộ file của nhân viên về nguyên trạng ban đầu và cho phép nhân viên đăng nhập sử dụng lại máy."
                />
                <Space>
                  <Button
                    type="primary"
                    loading={submitting}
                    icon={<UnlockOutlined />}
                    onClick={() => void handleUnlock()}
                  >
                    Mở khóa &amp; giải mã dữ liệu
                  </Button>
                  <Button disabled={submitting} onClick={onClose}>
                    Đóng
                  </Button>
                </Space>
              </>
            )}

            {(state === 'Locking' || state === 'Unlocking') && (
              <>
                <Alert
                  type="warning"
                  showIcon
                  style={{ marginBottom: 16 }}
                  message="Tiến trình trước đó bị gián đoạn"
                  description="Dữ liệu từng file vẫn an toàn. Bạn có thể tiếp tục hoàn tất thao tác hoặc mở khóa giải mã máy."
                />
                <Space wrap>
                  {state === 'Locking' && (
                    <Button
                      type="primary"
                      danger
                      loading={submitting}
                      icon={<LockOutlined />}
                      onClick={() => void handleLock({})}
                    >
                      Tiếp tục khóa máy
                    </Button>
                  )}
                  <Button
                    type="primary"
                    loading={submitting}
                    icon={<UnlockOutlined />}
                    onClick={() => void handleUnlock()}
                  >
                    Mở khóa &amp; giải mã dữ liệu
                  </Button>
                  <Button disabled={submitting} onClick={onClose}>
                    Đóng
                  </Button>
                </Space>
              </>
            )}
          </>
        )
      )}
    </Modal>
  );
}
