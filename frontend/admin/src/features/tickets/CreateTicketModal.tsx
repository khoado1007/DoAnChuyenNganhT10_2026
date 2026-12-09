import { useEffect } from 'react';
import { Alert, Form, Input, Modal, Select, Space } from 'antd';
import { TICKET_CATEGORY_OPTIONS, TICKET_PRIORITY_OPTIONS } from '../../constants/tickets';
import type { CreateTicketRequest } from '../../types/ticket';
import { modalCloseGuard } from '../../utils/form';
import type { AssetSelectOption } from './useEmployeeAssetOptions';

const { TextArea } = Input;

/** Props cho modal tạo yêu cầu hỗ trợ mới của nhân viên. */
export interface CreateTicketModalProps {
  open: boolean;
  saving: boolean;
  error: string;
  assetOptions: AssetSelectOption[];
  defaultAssetId?: string;
  onCancel: () => void;
  onSubmit: (values: CreateTicketRequest) => Promise<boolean>;
}

/** Biểu mẫu modal cho nhân viên gửi yêu cầu hỗ trợ mới (tùy chọn gắn thiết bị). */
export default function CreateTicketModal({
  open,
  saving,
  error,
  assetOptions,
  defaultAssetId,
  onCancel,
  onSubmit,
}: CreateTicketModalProps) {
  const [form] = Form.useForm<CreateTicketRequest>();

  useEffect(() => {
    if (open) {
      form.setFieldsValue({
        priority: 'Medium',
        category: 'Hardware',
        assetId: defaultAssetId ?? undefined,
      });
    }
  }, [open, defaultAssetId, form]);

  async function handleFinish(values: CreateTicketRequest) {
    const created = await onSubmit(values);
    if (created) {
      form.resetFields();
    }
  }

  return (
    <Modal
      open={open}
      title="Gửi yêu cầu hỗ trợ"
      okText="Gửi yêu cầu"
      cancelText="Hủy"
      confirmLoading={saving}
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, onCancel)}
      onOk={() => form.submit()}
      destroyOnHidden
    >
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}
      <Form
        form={form}
        layout="vertical"
        onFinish={values => void handleFinish(values)}
        initialValues={{ priority: 'Medium', category: 'Hardware' }}
      >
        <Form.Item
          name="title"
          label="Tiêu đề"
          rules={[
            { required: true, whitespace: true, message: 'Vui lòng nhập tiêu đề.' },
            {
              validator: (_, value?: string) =>
                !value || value.trim().length >= 5
                  ? Promise.resolve()
                  : Promise.reject(new Error('Tiêu đề tối thiểu 5 ký tự (không tính khoảng trắng).')),
            },
            { max: 500, message: 'Tiêu đề tối đa 500 ký tự.' },
          ]}
        >
          <Input maxLength={500} placeholder="Ví dụ: Máy tính không kết nối được mạng" />
        </Form.Item>
        <Form.Item
          name="description"
          label="Mô tả sự cố"
          rules={[
            { required: true, whitespace: true, message: 'Vui lòng nhập mô tả sự cố.' },
            {
              validator: (_, value?: string) =>
                !value || value.trim().length >= 10
                  ? Promise.resolve()
                  : Promise.reject(new Error('Mô tả tối thiểu 10 ký tự (không tính khoảng trắng).')),
            },
            { max: 4000, message: 'Mô tả tối đa 4000 ký tự.' },
          ]}
        >
          <TextArea
            rows={4}
            maxLength={4000}
            showCount
            placeholder="Mô tả hiện tượng, thời điểm và những gì bạn đã thử."
          />
        </Form.Item>
        <Form.Item name="assetId" label="Thiết bị liên quan (tùy chọn)">
          <Select
            allowClear
            showSearch
            optionFilterProp="label"
            placeholder="Chọn máy tính hoặc thiết bị đang gặp sự cố"
            options={assetOptions}
          />
        </Form.Item>
        <Space size="large" wrap>
          <Form.Item name="category" label="Danh mục" rules={[{ required: true }]}>
            <Select style={{ width: 200 }} options={TICKET_CATEGORY_OPTIONS} />
          </Form.Item>
          <Form.Item name="priority" label="Ưu tiên" rules={[{ required: true }]}>
            <Select style={{ width: 180 }} options={TICKET_PRIORITY_OPTIONS} />
          </Form.Item>
        </Space>
      </Form>
    </Modal>
  );
}
