import { Button, Card, Form, Input, Select, Typography } from 'antd';
import { AGENT_MODE_OPTIONS } from '../constants/agents';
import type { IssueEnrollmentTokenRequest } from '../types/agent';
import type { AssetResponse } from '../types/asset';

/** Thông tin tài sản tối thiểu dùng để chọn cấp token đăng ký Agent (ISP). */
export type EnrollableAsset = Pick<AssetResponse, 'id' | 'assetCode' | 'name'>;

/** Props cho thẻ tạo nhanh tài sản và cấp token đăng ký Agent. */
export interface AgentEnrollmentCardProps {
  availableAssets: EnrollableAsset[];
  loading: boolean;
  busy: boolean;
  onCreateAsset: (values: { assetCode: string; name: string }) => Promise<boolean>;
  onIssueToken: (values: IssueEnrollmentTokenRequest) => Promise<void>;
}

/** Thẻ chuẩn bị đăng ký Agent: tạo nhanh tài sản và cấp token dùng một lần (15 phút). */
export default function AgentEnrollmentCard({
  availableAssets,
  loading,
  busy,
  onCreateAsset,
  onIssueToken,
}: AgentEnrollmentCardProps) {
  const [assetForm] = Form.useForm<{ assetCode: string; name: string }>();
  const [tokenForm] = Form.useForm<IssueEnrollmentTokenRequest>();

  async function handleCreateAsset(values: { assetCode: string; name: string }) {
    const created = await onCreateAsset(values);
    if (created) {
      assetForm.resetFields();
    }
  }

  return (
    <Card title="Chuẩn bị đăng ký">
      <Form
        form={assetForm}
        layout="inline"
        onFinish={values => void handleCreateAsset(values)}
      >
        <Form.Item
          name="assetCode"
          label="Mã tài sản"
          rules={[{ required: true, whitespace: true }]}
        >
          <Input maxLength={50} placeholder="PC-001" />
        </Form.Item>
        <Form.Item name="name" label="Tên tài sản" rules={[{ required: true, whitespace: true }]}>
          <Input maxLength={200} placeholder="Máy phòng IT" />
        </Form.Item>
        <Form.Item>
          <Button htmlType="submit" loading={busy}>
            Tạo tài sản
          </Button>
        </Form.Item>
      </Form>

      <Form
        form={tokenForm}
        layout="vertical"
        initialValues={{ mode: 'real' }}
        style={{ marginTop: 20, maxWidth: 560 }}
        onFinish={values => void onIssueToken(values)}
      >
        <Form.Item
          name="assetId"
          label="Tài sản chưa đăng ký Agent"
          rules={[{ required: true }]}
        >
          <Select
            loading={loading}
            placeholder="Chọn tài sản"
            options={availableAssets.map(asset => ({
              value: asset.id,
              label: `${asset.assetCode} · ${asset.name}`,
            }))}
          />
        </Form.Item>
        <Form.Item name="mode" label="Chế độ" rules={[{ required: true }]}>
          <Select options={AGENT_MODE_OPTIONS} />
        </Form.Item>
        <Button type="primary" htmlType="submit" loading={busy} disabled={availableAssets.length === 0}>
          Cấp token đăng ký
        </Button>
        <Typography.Paragraph type="secondary" style={{ marginTop: 8 }}>
          Token có hiệu lực 15 phút, dùng một lần. Cấp token mới sẽ hủy token cũ chưa dùng của tài
          sản.
        </Typography.Paragraph>
      </Form>
    </Card>
  );
}
