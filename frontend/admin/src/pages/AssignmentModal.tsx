import { useEffect, useState } from 'react';
import { Alert, Button, Form, Input, Modal, Popconfirm, Select, Space, Table, Tag } from 'antd';
import {
  assignAsset,
  getAsset,
  listAssignments,
  returnAsset,
  revokeAsset,
} from '../api/assets';
import { listTickets } from '../api/tickets';
import { listAllUsers, listUsers } from '../api/users';
import { TicketPriorityTag, TicketStatusTag } from '../components/StatusTags';
import { ASSIGNMENT_STATUS_LABELS } from '../constants/assets';
import type { AssetResponse } from '../types/asset';
import type { AssignmentResponse } from '../types/assignment';
import type { UserResponse } from '../types/auth';
import type { TicketListItem } from '../types/ticket';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';
import { formatDateTime } from '../utils/format';

/** Thông tin tài sản tối thiểu cần cho modal bàn giao / lịch sử (ISP). */
export type AssignableAssetSummary = Pick<AssetResponse, 'id' | 'assetCode' | 'status' | 'lockState'>;

/** Props cho modal quản lý bàn giao và lịch sử tài sản. */
export interface AssignmentModalProps {
  asset: AssignableAssetSummary;
  onClose: () => void;
  onChanged: () => void;
}

/** Quản lý lịch sử bàn giao, cấp phát/trả/thu hồi và xem ticket gắn với một tài sản. */
export default function AssignmentModal({ asset, onClose, onChanged }: AssignmentModalProps) {
  const [currentStatus, setCurrentStatus] = useState(asset.status);
  const [currentLockState, setCurrentLockState] = useState(asset.lockState ?? 'Unlocked');
  const [rows, setRows] = useState<AssignmentResponse[]>([]);
  const [assetTickets, setAssetTickets] = useState<TicketListItem[]>([]);
  const [users, setUsers] = useState<UserResponse[]>([]);
  const [search, setSearch] = useState('');
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [userLoading, setUserLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [userError, setUserError] = useState('');
  const [notes, setNotes] = useState('');
  const [form] = Form.useForm<{ userId: string }>();

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError('');
    Promise.all([
      listAssignments(asset.id, controller.signal),
      getAsset(asset.id, controller.signal),
      listTickets({ assetId: asset.id, pageSize: 10 }, controller.signal).catch(() => ({
        items: [] as TicketListItem[],
      })),
    ])
      .then(([data, detail, ticketData]) => {
        if (!controller.signal.aborted) {
          setRows(data);
          setCurrentStatus(detail.status);
          setCurrentLockState(detail.lockState ?? 'Unlocked');
          setAssetTickets(ticketData.items);
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(cause, 'Không tải được lịch sử bàn giao.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });
    return () => controller.abort();
  }, [asset.id, revision]);

  useEffect(() => {
    const controller = new AbortController();
    setUserLoading(true);
    setUserError('');
    const loader = search.trim()
      ? listUsers({ pageSize: 100, search: search.trim() }, controller.signal).then(data => data.items)
      : listAllUsers(controller.signal);

    loader
      .then(items => {
        if (!controller.signal.aborted) {
          setUsers(items.filter(user => user.role === 'Employee' && user.status === 'Active'));
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setUserError(getErrorMessage(cause, 'Không tải được danh sách nhân viên.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setUserLoading(false);
        }
      });
    return () => controller.abort();
  }, [search]);

  const active = rows.find(row => row.status === 'Active');

  async function mutate(action: 'assign' | 'return' | 'revoke', userId?: string) {
    setSaving(true);
    setError('');
    try {
      if (action === 'assign' && userId) {
        await assignAsset(asset.id, { userId, notes });
      } else if (action === 'return') {
        await returnAsset(asset.id, { assignmentId: active?.id, notes });
      } else if (action === 'revoke') {
        await revokeAsset(asset.id, { assignmentId: active?.id, notes });
      }
      setNotes('');
      setRevision(value => value + 1);
      onChanged();
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không lưu được cấp phát.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal
      title={`Bàn giao / lịch sử ${asset.assetCode}`}
      open
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, onClose)}
      footer={null}
      width={900}
    >
      <p>
        Bàn giao ghi nhận người chịu trách nhiệm tài sản. Mọi nhân viên đang hoạt động vẫn có thể
        đăng nhập các máy đang hoạt động.
      </p>
      {error && <Alert type="error" showIcon message={error} />}
      {userError && <Alert type="error" showIcon message={userError} />}
      <Button
        style={{ marginBlock: 12 }}
        disabled={saving}
        onClick={() => setRevision(value => value + 1)}
      >
        Làm mới lịch sử
      </Button>

      <Table<AssignmentResponse>
        rowKey="id"
        dataSource={rows}
        loading={loading}
        size="small"
        scroll={{ x: 780 }}
        pagination={{ pageSize: 5 }}
        columns={[
          { title: 'Người nhận', dataIndex: 'username' },
          {
            title: 'Ngày cấp',
            dataIndex: 'assignedAt',
            render: (value: string) => new Date(value).toLocaleString('vi-VN'),
          },
          { title: 'Người cấp', dataIndex: 'assignedBy' },
          {
            title: 'Trạng thái',
            dataIndex: 'status',
            render: (value: AssignmentResponse['status']) => (
              <Tag>{ASSIGNMENT_STATUS_LABELS[value]}</Tag>
            ),
          },
          {
            title: 'Ngày đóng',
            dataIndex: 'returnedAt',
            render: (value: string | null) =>
              value ? new Date(value).toLocaleString('vi-VN') : '—',
          },
          { title: 'Người đóng', dataIndex: 'closedBy' },
          { title: 'Ghi chú cấp', dataIndex: 'notes' },
          { title: 'Ghi chú đóng', dataIndex: 'closeNotes' },
        ]}
        locale={{ emptyText: 'Chưa có lịch sử cấp phát' }}
      />

      {!loading && (
        <>
          <label htmlFor="assignment-notes">Ghi chú thao tác</label>
          <Input.TextArea
            id="assignment-notes"
            maxLength={1000}
            value={notes}
            disabled={saving}
            onChange={event => setNotes(event.target.value)}
            style={{ marginBlock: 8 }}
          />
          {active ? (
            <Space wrap>
              <Popconfirm
                title="Xác nhận nhân viên đã hoàn trả thiết bị?"
                okText="Xác nhận trả"
                cancelText="Hủy"
                disabled={saving}
                onConfirm={() => void mutate('return')}
              >
                <Button loading={saving}>Xác nhận trả</Button>
              </Popconfirm>
              <Popconfirm
                title="Thu hồi thiết bị khỏi nhân viên này?"
                description="Phiên làm việc đang mở của nhân viên trên máy này (nếu có) sẽ bị đóng ngay."
                okText="Thu hồi"
                okButtonProps={{ danger: true }}
                cancelText="Hủy"
                disabled={saving}
                onConfirm={() => void mutate('revoke')}
              >
                <Button danger loading={saving}>
                  Thu hồi
                </Button>
              </Popconfirm>
            </Space>
          ) : currentLockState !== 'Unlocked' ? (
            <Alert
              type="warning"
              showIcon
              message="Thiết bị đang bị khóa bảo mật. Vui lòng mở khóa máy trước khi cấp phát."
            />
          ) : currentStatus === 'Available' ? (
            <Form
              form={form}
              layout="vertical"
              onFinish={values => void mutate('assign', values.userId)}
              disabled={saving}
            >
              <Input.Search
                placeholder="Tìm nhân viên theo tên đăng nhập"
                maxLength={100}
                onSearch={value => {
                  form.resetFields();
                  setSearch(value);
                }}
                style={{ marginBlock: 12 }}
              />
              <Form.Item
                name="userId"
                label="Người nhận"
                rules={[{ required: true, message: 'Chọn nhân viên nhận tài sản.' }]}
              >
                <Select
                  loading={userLoading}
                  options={users.map(user => ({ value: user.id, label: user.username }))}
                  placeholder="Chọn nhân viên đang hoạt động"
                />
              </Form.Item>
              <Button htmlType="submit" type="primary" loading={saving} disabled={userLoading}>
                Xác nhận cấp phát
              </Button>
            </Form>
          ) : (
            <Alert type="info" message="Chỉ tài sản sẵn sàng mới có thể cấp phát." />
          )}

          <h4 style={{ marginTop: 20, marginBottom: 8 }}>
            Yêu cầu hỗ trợ gắn với thiết bị này ({assetTickets.length})
          </h4>
          <Table<TicketListItem>
            rowKey="id"
            dataSource={assetTickets}
            size="small"
            scroll={{ x: 640 }}
            pagination={{ pageSize: 5 }}
            locale={{ emptyText: 'Chưa có yêu cầu hỗ trợ nào gắn với thiết bị này' }}
            columns={[
              { title: 'Mã ticket', dataIndex: 'ticketNumber' },
              { title: 'Tiêu đề', dataIndex: 'title', ellipsis: true },
              { title: 'Người báo', dataIndex: 'createdByName' },
              {
                title: 'Ưu tiên',
                dataIndex: 'priority',
                render: value => <TicketPriorityTag priority={value} />,
              },
              {
                title: 'Trạng thái',
                dataIndex: 'status',
                render: value => <TicketStatusTag status={value} />,
              },
              {
                title: 'Ngày gửi',
                dataIndex: 'createdAt',
                render: (value: string) => formatDateTime(value),
              },
            ]}
          />
        </>
      )}
    </Modal>
  );
}
