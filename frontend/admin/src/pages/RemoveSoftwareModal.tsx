import { useEffect, useRef, useState } from 'react';
import { Alert, Button, Form, Input, Modal, Space } from 'antd';
import { ApiError } from '../api/client';
import { removeMachineSoftware } from '../api/machines';
import { softwareKindLabel } from '../constants/machine-information';
import type { DeviceSession } from '../types/machine';
import type { MachineInformation, Software } from '../types/machine-information';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';

interface ApprovalValues {
  adminUsername: string;
  adminPassword: string;
}

/** Props cho modal xác nhận quyền Admin trước khi gỡ phần mềm mô phỏng trên máy. */
export interface RemoveSoftwareModalProps {
  session: Pick<DeviceSession, 'deviceId' | 'sessionId' | 'deviceName'>;
  item: Software;
  revision: string;
  onClose: () => void;
  onRemoved: (value: MachineInformation) => void;
  onReload: () => void;
}

/** Modal yêu cầu Admin nhập thông tin xác nhận để xóa một phần mềm mà vẫn giữ phiên nhân viên. */
export default function RemoveSoftwareModal({
  session,
  item,
  revision,
  onClose,
  onRemoved,
  onReload,
}: RemoveSoftwareModalProps) {
  const [form] = Form.useForm<ApprovalValues>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [changed, setChanged] = useState(false);
  const active = useRef<AbortController | null>(null);

  useEffect(
    () => () => {
      active.current?.abort();
    },
    [],
  );

  async function remove(values: ApprovalValues) {
    if (busy || changed || !item.id) return;
    setBusy(true);
    setError('');
    const controller = new AbortController();
    active.current = controller;
    // Xóa mật khẩu Admin khỏi form ngay lập tức trước khi gửi request.
    form.setFieldValue('adminPassword', '');
    try {
      const result = await removeMachineSoftware(
        session.deviceId,
        session.sessionId,
        item.id,
        { ...values, revision },
        controller.signal,
      );
      if (!controller.signal.aborted) {
        onRemoved(result);
      }
    } catch (cause) {
      if (!controller.signal.aborted) {
        setError(getErrorMessage(cause, 'Không thể xóa phần mềm.'));
        setChanged(cause instanceof ApiError && [404, 409].includes(cause.status));
      }
    } finally {
      if (!controller.signal.aborted) {
        setBusy(false);
      }
    }
  }

  return (
    <Modal
      title="Admin xác nhận xóa phần mềm"
      open
      footer={null}
      onCancel={modalCloseGuard(busy, onClose)}
      closable={!busy}
      maskClosable={!busy}
      keyboard={!busy}
    >
      <p>
        <strong>{item.name}</strong>
      </p>
      <p>
        {softwareKindLabel(item.kind)} · {session.deviceName}
      </p>
      <p>Admin xác nhận để xóa mục này khỏi danh sách mô phỏng. Phiên nhân viên vẫn được giữ.</p>
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 16 }} />}
      <Form
        form={form}
        layout="vertical"
        onFinish={values => void remove(values)}
        disabled={busy || changed}
        preserve={false}
      >
        <Form.Item
          name="adminUsername"
          label="Tài khoản Admin"
          rules={[{ required: true, whitespace: true, message: 'Nhập tài khoản Admin.' }]}
        >
          <Input maxLength={100} autoComplete="off" autoFocus />
        </Form.Item>
        <Form.Item
          name="adminPassword"
          label="Mật khẩu Admin"
          rules={[{ required: true, message: 'Nhập mật khẩu Admin.' }]}
        >
          <Input.Password maxLength={256} autoComplete="off" />
        </Form.Item>
        <Space wrap>
          <Button danger type="primary" htmlType="submit" loading={busy} disabled={changed}>
            Xác nhận và xóa
          </Button>
          <Button disabled={busy} onClick={onClose}>
            Hủy
          </Button>
        </Space>
      </Form>
      {changed && (
        <Button style={{ marginTop: 12 }} onClick={onReload}>
          Đóng và tải lại
        </Button>
      )}
    </Modal>
  );
}
