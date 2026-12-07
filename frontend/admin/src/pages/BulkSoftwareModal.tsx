import { useState } from 'react';
import { Alert, Button, Card, Form, Input, Modal, Select, Space, Table } from 'antd';
import { addBulkSoftware, listAssets } from '../api/assets';
import { isSimulatableAssetType } from '../constants/assets';
import { softwareKinds } from '../constants/machine-information';
import { useAsyncData } from '../hooks/useAsyncData';
import type { AssetResponse } from '../types/asset';
import type {
  BulkSoftwareMachineResult,
  BulkSoftwareResult,
  SoftwareKind,
} from '../types/machine-information';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';
import { toOptionalText } from '../utils/format';

interface SoftwareFormItem {
  name: string;
  kind: SoftwareKind;
  version?: string;
  filePath?: string;
}

interface BulkSoftwareFormValues {
  assetIds: string[];
  software: SoftwareFormItem[];
}

/** Thêm cùng một danh sách phần mềm khai báo vào nhiều máy mô phỏng; giữ nguyên các mục đã có. */
export default function BulkSoftwareModal({ onClose }: { onClose: () => void }) {
  const [form] = Form.useForm<BulkSoftwareFormValues>();
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState('');
  const [result, setResult] = useState<BulkSoftwareResult | null>(null);
  const assetIds = Form.useWatch('assetIds', form) as string[] | undefined;
  const software = Form.useWatch('software', form) as SoftwareFormItem[] | undefined;

  const {
    data: assets,
    loading,
    error: loadError,
    reload,
  } = useAsyncData<AssetResponse[]>(
    async signal => {
      const items = await listAssets(signal);
      return items.filter(item => isSimulatableAssetType(item.type));
    },
    [],
    {
      initialData: [],
      fallbackError: 'Không tải được danh sách máy.',
    },
  );

  async function save(values: BulkSoftwareFormValues) {
    setSaving(true);
    setSaveError('');
    try {
      const data = await addBulkSoftware({
        assetIds: values.assetIds,
        software: values.software.map(item => ({
          name: item.name.trim(),
          kind: item.kind,
          version: toOptionalText(item.version),
          filePath: toOptionalText(item.filePath),
        })),
      });
      setResult(data);
    } catch (cause) {
      setSaveError(getErrorMessage(cause, 'Không thêm được phần mềm. Vui lòng thử lại.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal
      title="Thêm phần mềm hàng loạt"
      open
      width={820}
      footer={null}
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, onClose)}
    >
      <p>
        Khai báo ứng dụng hoặc dịch vụ cho một hay nhiều máy mô phỏng. Không tính quota và không ghi
        nhật ký file.
      </p>
      {result ? (
        <>
          <Alert
            type="success"
            showIcon
            message={`Đã thêm ${result.added} mục; bỏ qua ${result.skipped} mục trùng.`}
            style={{ marginBottom: 16 }}
          />
          <Table<BulkSoftwareMachineResult>
            rowKey="assetId"
            size="small"
            dataSource={result.machines}
            pagination={false}
            scroll={{ x: 400 }}
            columns={[
              { title: 'Máy', dataIndex: 'assetName' },
              { title: 'Đã thêm', dataIndex: 'added', width: 90 },
              { title: 'Bỏ qua', dataIndex: 'skipped', width: 90 },
            ]}
          />
          <Button type="primary" onClick={onClose} style={{ marginTop: 16 }}>
            Đóng
          </Button>
        </>
      ) : (
        <>
          <Alert
            type="info"
            showIcon
            message="Mục cùng tên và phân loại sẽ được bỏ qua; giữ nguyên bản đang có trên từng máy."
            style={{ marginBottom: 16 }}
          />
          {loading && <p role="status">Đang tải danh sách máy…</p>}
          {loadError && (
            <Alert
              type="error"
              showIcon
              message={loadError}
              action={<Button onClick={reload}>Tải lại danh sách máy</Button>}
            />
          )}
          {!loading && !loadError && assets.length === 0 && (
            <Alert
              type="info"
              showIcon
              message="Chưa có thiết bị. Thêm tài sản trước khi khai báo phần mềm."
            />
          )}
          {!loading && !loadError && assets.length > 0 && (
            <Form
              form={form}
              layout="vertical"
              onFinish={values => void save(values)}
              disabled={saving}
              initialValues={{ assetIds: [], software: [{}] }}
            >
              {saveError && (
                <Alert type="error" showIcon message={saveError} style={{ marginBottom: 16 }} />
              )}
              <Form.Item
                name="assetIds"
                label="Máy áp dụng"
                extra="Chọn tối đa 50 máy. Cùng danh sách bên dưới sẽ được thêm vào mỗi máy."
                rules={[
                  { required: true, type: 'array', min: 1, message: 'Chọn ít nhất một máy.' },
                  { type: 'array', max: 50, message: 'Chọn tối đa 50 máy mỗi lần.' },
                ]}
              >
                <Select
                  mode="multiple"
                  showSearch
                  optionFilterProp="label"
                  maxTagCount="responsive"
                  maxCount={50}
                  placeholder="Tìm theo mã hoặc tên máy"
                  options={assets.map(asset => ({
                    value: asset.id,
                    label: `${asset.assetCode} · ${asset.name}`,
                  }))}
                />
              </Form.Item>
              <Form.List
                name="software"
                rules={[
                  {
                    validator: async (_, items) => {
                      if (!items?.length || items.length > 200) {
                        throw new Error('Nhập từ 1 đến 200 phần mềm mỗi lần.');
                      }
                    },
                  },
                ]}
              >
                {(fields, { add, remove }, { errors }) => (
                  <>
                    <h3>Danh sách phần mềm ({fields.length}/200)</h3>
                    {fields.map(field => (
                      <Card
                        key={field.key}
                        size="small"
                        style={{ marginBottom: 12 }}
                        title={`Mục ${field.name + 1}`}
                        extra={
                          <Button
                            danger
                            disabled={saving || fields.length <= 1}
                            onClick={() => remove(field.name)}
                          >
                            Xóa mục
                          </Button>
                        }
                      >
                        <Form.Item
                          name={[field.name, 'name']}
                          label="Tên phần mềm"
                          rules={[{ required: true, whitespace: true, message: 'Nhập tên phần mềm.' }]}
                        >
                          <Input maxLength={200} />
                        </Form.Item>
                        <Form.Item
                          name={[field.name, 'kind']}
                          label="Phân loại"
                          rules={[{ required: true, message: 'Chọn App hoặc Service.' }]}
                        >
                          <Select options={softwareKinds} />
                        </Form.Item>
                        <Form.Item name={[field.name, 'version']} label="Phiên bản">
                          <Input maxLength={100} />
                        </Form.Item>
                        <Form.Item
                          name={[field.name, 'filePath']}
                          label="Đường dẫn (Admin)"
                          extra="Nhân viên không nhìn thấy đường dẫn này."
                        >
                          <Input maxLength={1000} />
                        </Form.Item>
                      </Card>
                    ))}
                    <Form.ErrorList errors={errors} />
                    <Button disabled={saving || fields.length >= 200} onClick={() => add({})}>
                      Thêm mục
                    </Button>
                  </>
                )}
              </Form.List>
              <p>
                {software?.length ?? 1} mục áp dụng cho {assetIds?.length ?? 0} máy.
              </p>
              <Space wrap>
                <Button type="primary" htmlType="submit" loading={saving}>
                  Áp dụng danh sách
                </Button>
                <Button disabled={saving} onClick={onClose}>
                  Hủy
                </Button>
              </Space>
            </Form>
          )}
        </>
      )}
    </Modal>
  );
}
