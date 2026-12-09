import { useCallback, useEffect, useState } from 'react';
import { ReloadOutlined } from '@ant-design/icons';
import { Alert, Button, Card, Popconfirm, Space, Table, Tag, Typography } from 'antd';
import {
  disableAgent,
  issueEnrollmentToken,
  issueRecoveryToken,
  listAgents,
} from '../api/agents';
import { createAsset, listAssets } from '../api/assets';
import PageHeader from '../components/PageHeader';
import { AGENT_MODE_TAGS, getAgentPolicyTag } from '../constants/agents';
import type { AgentMode, AgentResponse, AgentTokenResponse } from '../types/agent';
import type { AssetResponse } from '../types/asset';
import { getErrorMessage } from '../utils/errors';
import AgentEnrollmentCard from './AgentEnrollmentCard';
import AgentRecoveryModal, { type RecoveryTarget } from './AgentRecoveryModal';
import AgentTokenModal from './AgentTokenModal';

/** Theo dõi Agent đã đăng ký, cấp token đăng ký mới và phục hồi / vô hiệu hóa Agent. */
export default function AgentsPage() {
  const [agents, setAgents] = useState<AgentResponse[]>([]);
  const [assets, setAssets] = useState<AssetResponse[]>([]);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [token, setToken] = useState<AgentTokenResponse | null>(null);
  const [recoveryTarget, setRecoveryTarget] = useState<RecoveryTarget | null>(null);

  const refresh = useCallback(async (signal?: AbortSignal) => {
    try {
      const [rows, inventory] = await Promise.all([listAgents(signal), listAssets(signal)]);
      if (signal?.aborted) return;
      setAgents(rows);
      setAssets(inventory);
      setError('');
    } catch (cause) {
      if (!signal?.aborted) {
        setError(getErrorMessage(cause, 'Không tải được danh sách Agent.'));
      }
    } finally {
      if (!signal?.aborted) {
        setLoading(false);
      }
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void refresh(controller.signal);
    return () => controller.abort();
  }, [refresh]);

  async function mutate(action: () => Promise<void>): Promise<boolean> {
    setBusy(true);
    setError('');
    try {
      await action();
      await refresh();
      return true;
    } catch (cause) {
      setError(getErrorMessage(cause, 'Thao tác thất bại.'));
      return false;
    } finally {
      setBusy(false);
    }
  }

  const availableAssets = assets.filter(
    asset =>
      !agents.some(agent => agent.assetId === asset.id && agent.policy !== 'revoked') &&
      !['Disabled', 'Retired'].includes(asset.status),
  );

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="QUẢN TRỊ"
        title="Agent"
        description="Đăng ký, theo dõi cấu hình thu thập và phục hồi Agent."
        actions={
          <Button icon={<ReloadOutlined />} loading={loading} onClick={() => void refresh()}>
            Làm mới
          </Button>
        }
      />

      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 16 }} />}

      <Alert
        type="info"
        showIcon
        message="Real thu thập thông tin máy khi được đồng ý; Simulated gửi dữ liệu giả lập. Hai Agent chạy trên một máy không đại diện cho hai máy vật lý."
        style={{ marginBottom: 16 }}
      />

      <Space direction="vertical" size={16} style={{ width: '100%' }}>
        <AgentEnrollmentCard
          availableAssets={availableAssets}
          loading={loading}
          busy={busy}
          onCreateAsset={values =>
            mutate(async () => {
              await createAsset(values);
            })
          }
          onIssueToken={async values => {
            await mutate(async () => {
              setToken(await issueEnrollmentToken(values));
            });
          }}
        />

        <Card title="Agent đã đăng ký">
          <Table<AgentResponse>
            rowKey="id"
            loading={loading}
            dataSource={agents}
            scroll={{ x: 1200 }}
            locale={{ emptyText: 'Chưa có Agent đăng ký' }}
            pagination={{ pageSize: 10 }}
            columns={[
              {
                title: 'Tài sản / Agent',
                key: 'identity',
                render: (_, row) => (
                  <>
                    <b>{row.assetCode}</b>
                    <div>{row.hostname || 'Chưa có tên máy'}</div>
                    <Typography.Text type="secondary">{row.instanceId}</Typography.Text>
                  </>
                ),
              },
              {
                title: 'Chế độ',
                dataIndex: 'mode',
                render: (value: AgentMode) => {
                  const tag = AGENT_MODE_TAGS[value] ?? AGENT_MODE_TAGS.real;
                  return <Tag color={tag.color}>{tag.label}</Tag>;
                },
              },
              {
                title: 'Chính sách',
                dataIndex: 'policy',
                render: (value: string, row) => {
                  const tag = getAgentPolicyTag(value);
                  return (
                    <>
                      <Tag color={tag.color}>{tag.label}</Tag>
                      {row.revokedReason && (
                        <div style={{ fontSize: 12, color: '#8c8c8c', marginTop: 2 }}>
                          {row.revokedReason}
                        </div>
                      )}
                    </>
                  );
                },
              },
              { title: 'Vòng đời tài sản', dataIndex: 'assetStatus' },
              {
                title: 'Inventory',
                key: 'inventory',
                render: (_, row) => (
                  <>
                    {row.os}
                    <div>{row.cpu}</div>
                    {row.ramBytes > 0 && (
                      <div>
                        {(row.ramBytes / 1024 ** 3).toFixed(1)} GB RAM · v{row.agentVersion}
                      </div>
                    )}
                  </>
                ),
              },
              {
                title: 'Thao tác',
                key: 'actions',
                render: (_, row) => (
                  <Space size="small">
                    <Popconfirm
                      title="Vô hiệu hóa Agent?"
                      description="Máy chủ sẽ từ chối yêu cầu tiếp theo. Lịch sử vẫn được giữ."
                      onConfirm={() =>
                        void mutate(async () => {
                          await disableAgent(row.id);
                        })
                      }
                      disabled={row.policy !== 'active' || busy}
                    >
                      <Button danger size="small" disabled={row.policy !== 'active' || busy}>
                        Vô hiệu hóa
                      </Button>
                    </Popconfirm>
                    {row.policy !== 'revoked' && (
                      <Button
                        size="small"
                        disabled={busy}
                        onClick={() =>
                          setRecoveryTarget({
                            assetId: row.assetId,
                            assetCode: row.assetCode,
                            mode: row.mode,
                          })
                        }
                      >
                        Cấp lại / Phục hồi
                      </Button>
                    )}
                  </Space>
                ),
              },
            ]}
          />
        </Card>
      </Space>

      <AgentRecoveryModal
        target={recoveryTarget}
        busy={busy}
        onCancel={() => setRecoveryTarget(null)}
        onSubmit={async values => {
          if (!recoveryTarget) return;
          await mutate(async () => {
            const issued = await issueRecoveryToken({
              assetId: recoveryTarget.assetId,
              mode: values.mode,
              reason: values.reason,
            });
            setRecoveryTarget(null);
            setToken(issued);
          });
        }}
      />

      <AgentTokenModal token={token} onClose={() => setToken(null)} />
    </main>
  );
}
