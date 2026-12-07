import { useEffect, useState } from 'react';
import { Alert, Button, Card, Form, Input, InputNumber, Modal, Select, Space } from 'antd';
import type { Rule } from 'antd/es/form';
import { getMachineSpecification, updateMachineSpecification } from '../api/assets';
import { softwareKinds, specificationLabels } from '../constants/machine-information';
import type { MachineSpecification, Software } from '../types/machine-information';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';
import { toLocalIsoDate } from '../utils/format';

type SoftwareFormRow = Omit<Software, 'lastUsedAt'> & { lastUsedAt?: string };
type SpecificationFormValues = Omit<MachineSpecification, 'lastRestartedAt' | 'software'> & {
  lastRestartedAt?: string;
  software: SoftwareFormRow[];
};

const SPECIFICATION_ENTRIES = Object.entries(specificationLabels) as [
  keyof typeof specificationLabels,
  string,
][];

const DISK_ENCRYPTION_OPTIONS = [
  { value: true, label: 'Có' },
  { value: false, label: 'Không' },
];

/** Tạo quy tắc kiểm tra dung lượng ổ đĩa trống không vượt quá tổng dung lượng ổ đĩa. */
const diskFreeRules: Rule[] = [
  ({ getFieldValue }) => ({
    validator: async (_, value) => {
      const total = getFieldValue('diskTotalGb') as number | null | undefined;
      if (value != null && (total == null || value > total)) {
        throw new Error('Dung lượng trống cần có tổng ổ đĩa và không được lớn hơn tổng.');
      }
    },
  }),
];

/** Chọn control nhập liệu tương ứng theo kiểu dữ liệu của từng trường cấu hình. */
function renderSpecificationInput(key: keyof typeof specificationLabels) {
  if (key.endsWith('Gb')) {
    return <InputNumber min={0} style={{ width: '100%' }} />;
  }
  if (key === 'diskEncryption') {
    return <Select allowClear placeholder="Chưa khai báo" options={DISK_ENCRYPTION_OPTIONS} />;
  }
  if (key.endsWith('At')) {
    return <Input type="datetime-local" />;
  }
  return <Input maxLength={key.endsWith('Ip') ? 45 : 200} />;
}

/** Modal khai báo và cập nhật cấu hình phần cứng, phần mềm mô phỏng cho một tài sản. */
export default function SpecificationModal({
  assetId,
  onClose,
}: {
  assetId: string;
  onClose: () => void;
}) {
  const [form] = Form.useForm<SpecificationFormValues>();
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const [loaded, setLoaded] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setLoaded(false);
    setError('');
    getMachineSpecification(assetId, controller.signal)
      .then(value => {
        if (controller.signal.aborted) return;
        form.setFieldsValue({
          ...value,
          lastRestartedAt: toLocalIsoDate(value.lastRestartedAt),
          software: (value.software ?? []).map(item => ({
            ...item,
            lastUsedAt: toLocalIsoDate(item.lastUsedAt),
          })),
        });
        setLoaded(true);
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(cause, 'Không tải được cấu hình mô phỏng.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });
    return () => controller.abort();
  }, [assetId, attempt, form]);

  async function save(values: SpecificationFormValues) {
    setSaving(true);
    setError('');
    try {
      const baseFields = Object.fromEntries(
        SPECIFICATION_ENTRIES.map(([key]) => [key, values[key] ?? null]),
      ) as Omit<MachineSpecification, 'revision' | 'lastRestartedAt' | 'software'>;

      await updateMachineSpecification(assetId, {
        ...baseFields,
        revision: values.revision,
        lastRestartedAt: values.lastRestartedAt
          ? new Date(values.lastRestartedAt).toISOString()
          : null,
        software: (values.software ?? []).map(item => ({
          ...item,
          lastUsedAt: item.lastUsedAt ? new Date(item.lastUsedAt).toISOString() : null,
        })),
      });
      onClose();
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không lưu được cấu hình mô phỏng.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal
      title="Cấu hình mô phỏng"
      open
      width={800}
      footer={null}
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, onClose)}
    >
      <p>
        Dữ liệu khai báo cho máy mô phỏng. Không phải số liệu thu thập từ máy thật. Để trống nếu
        chưa biết.
      </p>
      {error && (
        <Alert
          type="error"
          showIcon
          message={error}
          action={
            <Button disabled={saving} onClick={() => setAttempt(value => value + 1)}>
              Tải lại
            </Button>
          }
        />
      )}
      {loading ? (
        <p role="status">Đang tải cấu hình…</p>
      ) : (
        loaded && (
          <Form
            form={form}
            layout="vertical"
            onFinish={values => void save(values)}
            disabled={saving}
          >
            <Form.Item name="revision" hidden>
              <Input />
            </Form.Item>

            {SPECIFICATION_ENTRIES.map(([key, label]) => (
              <Form.Item
                key={key}
                name={key}
                label={label}
                rules={key === 'diskFreeGb' ? diskFreeRules : undefined}
                dependencies={key === 'diskFreeGb' ? ['diskTotalGb'] : undefined}
              >
                {renderSpecificationInput(key)}
              </Form.Item>
            ))}

            <Form.List name="software">
              {(fields, { add, remove }) => (
                <>
                  <h3>Phần mềm ({fields.length}/200)</h3>
                  <p>
                    Do Admin quản lý; không tính quota hoặc ghi lịch sử file. Đường dẫn chỉ Admin
                    xem được.
                  </p>
                  {fields.map(field => (
                    <Card
                      key={field.key}
                      size="small"
                      style={{ marginBottom: 12 }}
                      title={`Phần mềm ${field.name + 1}`}
                      extra={
                        <Button danger disabled={saving} onClick={() => remove(field.name)}>
                          Xóa dòng
                        </Button>
                      }
                    >
                      <Form.Item name={[field.name, 'id']} hidden>
                        <Input />
                      </Form.Item>
                      <Form.Item
                        name={[field.name, 'name']}
                        label="Tên phần mềm"
                        rules={[{ required: true, whitespace: true }]}
                      >
                        <Input maxLength={200} />
                      </Form.Item>
                      <Form.Item
                        name={[field.name, 'kind']}
                        label="Phân loại"
                        rules={[
                          // Chỉ bắt buộc chọn `kind` cho dòng thêm mới (chưa có `id`); dòng cũ có thể giữ nguyên.
                          ({ getFieldValue }) => ({
                            validator: async (_, value) => {
                              const existingId = getFieldValue(['software', field.name, 'id']);
                              if (!existingId && !value) {
                                throw new Error('Chọn App hoặc Service.');
                              }
                            },
                          }),
                        ]}
                      >
                        <Select
                          aria-label="Phân loại"
                          allowClear
                          placeholder="Chưa phân loại"
                          options={softwareKinds}
                        />
                      </Form.Item>
                      <Form.Item name={[field.name, 'version']} label="Phiên bản">
                        <Input maxLength={100} />
                      </Form.Item>
                      <Form.Item name={[field.name, 'type']} label="Loại chi tiết (tùy chọn)">
                        <Input maxLength={100} />
                      </Form.Item>
                      <Form.Item name={[field.name, 'vulnerabilities']} label="Lỗ hổng">
                        <Input.TextArea maxLength={2000} />
                      </Form.Item>
                      <Form.Item name={[field.name, 'lastUsedAt']} label="Sử dụng gần nhất">
                        <Input type="datetime-local" />
                      </Form.Item>
                      <Form.Item name={[field.name, 'filePath']} label="Đường dẫn (chỉ Admin)">
                        <Input maxLength={1000} />
                      </Form.Item>
                    </Card>
                  ))}
                  <Button
                    disabled={saving || fields.length >= 200}
                    onClick={() => add({ kind: 'App' })}
                  >
                    Thêm phần mềm
                  </Button>
                </>
              )}
            </Form.List>

            <Space style={{ marginTop: 20 }}>
              <Button type="primary" htmlType="submit" loading={saving}>
                Lưu cấu hình
              </Button>
              <Button disabled={saving} onClick={onClose}>
                Hủy
              </Button>
            </Space>
          </Form>
        )
      )}
    </Modal>
  );
}
