import { useEffect } from 'react';
import { Alert, Button, Form, Input, Modal, Select, Space } from 'antd';
import { AGENT_MODE_OPTIONS, DEFAULT_AGENT_RECOVERY_REASON } from '../constants/agents';
import type { AgentMode, AgentResponse } from '../types/agent';
import { modalCloseGuard } from '../utils/form';

/** Dữ liệu tối thiểu của Agent cần thiết để cấp lại token phục hồi (ISP). */
export type RecoveryTarget = Pick<AgentResponse, 'assetId' | 'assetCode' | 'mode'>;

/** Props cho modal cấp lại token phục hồi Agent. */
export interface AgentRecoveryModalProps {
  target: RecoveryTarget | null;
  busy: boolean;
  onCancel: () => void;
  onSubmit: (values: { mode: AgentMode; reason: string }) => Promise<void>;
}

/** Modal xác nhận thu hồi Agent cũ và cấp token phục hồi mới cho tài sản. */
export default function AgentRecoveryModal({
  target,
  busy,
  onCancel,
  onSubmit,
}: AgentRecoveryModalProps) {
  const [form] = Form.useForm<{ mode: AgentMode; reason: string }>();

  useEffect(() => {
    if (target) {
      form.setFieldsValue({ mode: target.mode, reason: DEFAULT_AGENT_RECOVERY_REASON });
    }
  }, [target, form]);

  return (
    <Modal
      title={`Cấp lại token phục hồi cho tài sản: ${target?.assetCode}`}
      open={target !== null}
      onCancel={modalCloseGuard(busy, onCancel)}
      closable={!busy}
      maskClosable={!busy}
      keyboard={!busy}
      footer={null}
      destroyOnHidden
    >
      {target && (
        <Form
          form={form}
          layout="vertical"
          initialValues={{ mode: target.mode, reason: DEFAULT_AGENT_RECOVERY_REASON }}
          onFinish={values => void onSubmit(values)}
        >
          <Alert
            type="warning"
            showIcon
            message="Thao tác này sẽ thu hồi vĩnh viễn Agent hiện tại của tài sản này trên máy chủ. Credential cũ sẽ bị từ chối ngay lập tức."
            style={{ marginBottom: 16 }}
          />
          <Form.Item name="mode" label="Chế độ Agent" rules={[{ required: true }]}>
            <Select options={AGENT_MODE_OPTIONS} />
          </Form.Item>
          <Form.Item
            name="reason"
            label="Lý do cấp lại / phục hồi"
            rules={[{ required: true, whitespace: true }]}
          >
            <Input maxLength={200} placeholder="Ví dụ: Cài lại máy, mất state.json" />
          </Form.Item>
          <Space style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 16 }}>
            <Button disabled={busy} onClick={onCancel}>
              Hủy
            </Button>
            <Button type="primary" htmlType="submit" loading={busy}>
              Xác nhận cấp lại token
            </Button>
          </Space>
        </Form>
      )}
    </Modal>
  );
}
