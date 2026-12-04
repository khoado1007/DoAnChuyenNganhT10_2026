import { useEffect, useState } from 'react';
import { Alert, Button, Descriptions, Form, Input, Modal, Space, Spin, Tag } from 'antd';
import { LockOutlined, UnlockOutlined } from '@ant-design/icons';
import { api } from '../api/auth';
import type { AssetResponse, MachineLockResponse } from '../types/asset';

const lockStateTags: Record<string, { label: string; color: string }> = {
  Unlocked: { label: 'Đang mở', color: 'green' },
  Locking: { label: 'Đang khóa…', color: 'orange' },
  Locked: { label: 'Đã khóa (AES-256-GCM)', color: 'red' },
  Unlocking: { label: 'Đang mở khóa…', color: 'gold' },
};

export default function MachineLockModal({ asset, onClose, onChanged }: {
  asset: AssetResponse; onClose: () => void; onChanged: () => void;
}) {
  const [info, setInfo] = useState<MachineLockResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const [form] = Form.useForm<{ reason?: string }>();

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError('');
    api<MachineLockResponse>(`/machines/${encodeURIComponent(asset.id)}/lock`, { signal: controller.signal })
      .then(data => { if (!controller.signal.aborted) setInfo(data); })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Không tải được trạng thái khóa máy.'); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [asset.id, attempt]);

  async function lockMachine(values: { reason?: string }) {
    if (submitting) return;
    setSubmitting(true);
    setError('');
    try {
      await api<MachineLockResponse>(`/machines/${encodeURIComponent(asset.id)}/lock`, {
        method: 'POST',
        body: JSON.stringify({ reason: values.reason?.trim() || null }),
      });
      onChanged();
      onClose();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không khóa được máy.');
      setAttempt(v => v + 1);
    } finally {
      setSubmitting(false);
    }
  }

  async function unlockMachine() {
    if (submitting) return;
    setSubmitting(true);
    setError('');
    try {
      await api<MachineLockResponse>(`/machines/${encodeURIComponent(asset.id)}/unlock`, {
        method: 'POST',
        body: '{}',
      });
      onChanged();
      onClose();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : 'Không mở khóa được máy.');
      setAttempt(v => v + 1);
    } finally {
      setSubmitting(false);
    }
  }

  const state = info?.lockState ?? asset.lockState ?? 'Unlocked';
  const tag = lockStateTags[state] ?? lockStateTags.Unlocked;

  return <Modal
    title={`Bảo mật khóa máy · ${asset.assetCode} (${asset.name})`}
    open
    footer={null}
    destroyOnClose
    closable={!submitting}
    maskClosable={!submitting}
    keyboard={!submitting}
    onCancel={() => { if (!submitting) onClose(); }}
  >
    {loading ? <Spin aria-label="Đang tải trạng thái khóa" /> : <>
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}
      {info && <>
        <Descriptions bordered size="small" column={1} style={{ marginBottom: 16 }} items={[
          { key: 'state', label: 'Trạng thái hiện tại', children: <Tag color={tag.color}>{tag.label}</Tag> },
          ...(info.locked ? [
            { key: 'at', label: 'Thời điểm khóa', children: info.lockedAt ? new Date(info.lockedAt).toLocaleString('vi-VN') : '—' },
            { key: 'by', label: 'Người thực hiện', children: info.lockedByName || 'Quản trị viên' },
            { key: 'reason', label: 'Lý do khóa', children: info.reason || 'Không ghi lý do' },
            { key: 'files', label: 'File nhân viên đã mã hóa', children: `${info.encryptedFiles} file` },
          ] : []),
        ]} />

        {state === 'Unlocked' && <>
          <Alert
            type="warning"
            showIcon
            style={{ marginBottom: 16 }}
            message="Phòng thủ khi nghi lộ tài khoản hoặc ID máy"
            description="Khóa máy sẽ kết thúc ngay mọi phiên nhân viên trên máy này, chặn nhân viên đăng nhập lại và mã hóa hai chiều (AES-256-GCM) toàn bộ nội dung file của nhân viên trên máy. Tài khoản Quản trị viên và Kỹ thuật viên vẫn đăng nhập được vào profile riêng."
          />
          <Form form={form} layout="vertical" onFinish={lockMachine} disabled={submitting}>
            <Form.Item name="reason" label="Lý do khóa máy (tùy chọn)">
              <Input.TextArea maxLength={500} rows={3} placeholder="Ví dụ: Nghi ngờ lộ thông tin đăng nhập / ID máy, tạm khóa kiểm tra bảo mật…" />
            </Form.Item>
            <Space>
              <Button type="primary" danger htmlType="submit" loading={submitting} icon={<LockOutlined />}>
                Khóa máy &amp; mã hóa dữ liệu
              </Button>
              <Button disabled={submitting} onClick={onClose}>Hủy</Button>
            </Space>
          </Form>
        </>}

        {state === 'Locked' && <>
          <Alert
            type="info"
            showIcon
            style={{ marginBottom: 16 }}
            message="Mở khóa máy"
            description="Hệ thống sẽ giải mã toàn bộ file của nhân viên về nguyên trạng ban đầu và cho phép nhân viên đăng nhập sử dụng lại máy."
          />
          <Space>
            <Button type="primary" loading={submitting} icon={<UnlockOutlined />} onClick={() => void unlockMachine()}>
              Mở khóa &amp; giải mã dữ liệu
            </Button>
            <Button disabled={submitting} onClick={onClose}>Đóng</Button>
          </Space>
        </>}

        {(state === 'Locking' || state === 'Unlocking') && <>
          <Alert
            type="warning"
            showIcon
            style={{ marginBottom: 16 }}
            message="Tiến trình trước đó bị gián đoạn"
            description="Dữ liệu từng file vẫn an toàn. Bạn có thể tiếp tục hoàn tất thao tác hoặc mở khóa giải mã máy."
          />
          <Space wrap>
            {state === 'Locking' && <Button type="primary" danger loading={submitting} icon={<LockOutlined />} onClick={() => void lockMachine({})}>
              Tiếp tục khóa máy
            </Button>}
            <Button type="primary" loading={submitting} icon={<UnlockOutlined />} onClick={() => void unlockMachine()}>
              Mở khóa &amp; giải mã dữ liệu
            </Button>
            <Button disabled={submitting} onClick={onClose}>Đóng</Button>
          </Space>
        </>}
      </>}
    </>}
  </Modal>;
}
