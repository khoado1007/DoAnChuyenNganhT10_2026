import { useEffect } from 'react';
import { Alert, Button, Form, Input, Modal, Select } from 'antd';
import { ASSET_STATUS_OPTIONS, ASSET_TYPE_OPTIONS } from '../constants/assets';
import type { AssetResponse } from '../types/asset';
import { modalCloseGuard } from '../utils/form';

/** Giá trị biểu mẫu thêm mới hoặc chỉnh sửa tài sản. */
export type AssetFormValues = Omit<AssetResponse, 'id' | 'createdAt' | 'updatedAt'>;

/** Props cho modal thêm mới / cập nhật chi tiết tài sản. */
export interface AssetFormModalProps {
  open: boolean;
  editing: AssetResponse | null;
  saving: boolean;
  error: string;
  onCancel: () => void;
  onSubmit: (values: AssetFormValues) => Promise<boolean>;
}

/** Hộp thoại biểu mẫu tạo tài sản mới hoặc chỉnh sửa thông tin và vòng đời tài sản. */
export default function AssetFormModal({
  open,
  editing,
  saving,
  error,
  onCancel,
  onSubmit,
}: AssetFormModalProps) {
  const [form] = Form.useForm<AssetFormValues>();

  useEffect(() => {
    if (!open) return;
    form.resetFields();
    form.setFieldsValue(editing ?? { type: 'Desktop', status: 'Available' });
  }, [open, editing, form]);

  async function handleFinish(values: AssetFormValues) {
    const saved = await onSubmit(values);
    if (saved) {
      form.resetFields();
    }
  }

  return (
    <Modal
      title={editing ? `Chi tiết ${editing.assetCode}` : 'Thêm tài sản'}
      open={open}
      footer={null}
      destroyOnHidden
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, onCancel)}
    >
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}
      <Form form={form} layout="vertical" onFinish={values => void handleFinish(values)} disabled={saving}>
        {!editing && (
          <Form.Item name="assetCode" label="Mã tài sản" rules={[{ required: true, whitespace: true }]}>
            <Input maxLength={50} />
          </Form.Item>
        )}
        <Form.Item name="name" label="Tên thiết bị" rules={[{ required: true, whitespace: true }]}>
          <Input maxLength={200} />
        </Form.Item>
        <Form.Item name="type" label="Loại thiết bị" rules={[{ required: true }]}>
          <Select options={ASSET_TYPE_OPTIONS} />
        </Form.Item>
        <Form.Item name="serialNumber" label="Serial">
          <Input maxLength={100} />
        </Form.Item>
        <Form.Item name="manufacturer" label="Hãng sản xuất">
          <Input maxLength={100} />
        </Form.Item>
        <Form.Item name="model" label="Model">
          <Input maxLength={100} />
        </Form.Item>
        <Form.Item name="location" label="Vị trí">
          <Input maxLength={200} />
        </Form.Item>
        <Form.Item name="notes" label="Ghi chú">
          <Input.TextArea maxLength={1000} />
        </Form.Item>
        {editing && (
          <>
            <Form.Item name="status" label="Vòng đời" rules={[{ required: true }]}>
              <Select
                disabled={editing.status === 'Assigned' || editing.status === 'Retired'}
                options={ASSET_STATUS_OPTIONS.map(option => ({
                  ...option,
                  disabled: option.value === 'Assigned',
                }))}
              />
            </Form.Item>
            <Alert
              type="info"
              style={{ marginBottom: 16 }}
              message="Ngừng sử dụng là trạng thái cuối. Bàn giao chỉ ghi nhận trách nhiệm quản lý; mọi nhân viên đang hoạt động được sử dụng các máy đang hoạt động."
            />
          </>
        )}
        <Button type="primary" htmlType="submit" loading={saving}>
          Lưu tài sản
        </Button>
      </Form>
    </Modal>
  );
}
