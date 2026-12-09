import { useState } from 'react';
import { KeyOutlined, PlusOutlined, ReloadOutlined } from '@ant-design/icons';
import { Alert, Button, Input, Popconfirm, Space, Table, type FormInstance } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { createUser, listUsers, resetUserPassword, updateUser } from '../api/users';
import PageHeader from '../components/PageHeader';
import { UserRoleTag, UserStatusTag } from '../components/StatusTags';
import { INITIAL_USER_PASSWORD } from '../constants/users';
import { isDemoMode } from '../demo/mode';
import { useAsyncData } from '../hooks/useAsyncData';
import type { PagedResult } from '../types/api';
import type { UserResponse, UserRole, UserStatus } from '../types/auth';
import { getErrorMessage } from '../utils/errors';
import { applyApiFieldErrors } from '../utils/form';
import UserFormModal, { USER_FORM_FIELDS, type UserFormValues } from './UserFormModal';

/** Quản lý danh sách tài khoản, tìm kiếm, tạo/chỉnh sửa và đặt lại mật khẩu mặc định. */
export default function UsersPage() {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [modalError, setModalError] = useState('');
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState<UserResponse | null>(null);
  const [saving, setSaving] = useState(false);
  const [resetting, setResetting] = useState<string | null>(null);
  const [notice, setNotice] = useState('');

  const { data, loading, error, setError, reload } = useAsyncData<PagedResult<UserResponse> | null>(
    signal => listUsers({ page, pageSize: 10, search }, signal),
    [page, search],
    {
      initialData: null,
      fallbackError: 'Không tải được tài khoản.',
    },
  );

  function openForm(row: UserResponse | null) {
    setEditing(row);
    setModalError('');
    setFormOpen(true);
  }

  async function save(
    values: UserFormValues,
    form: FormInstance<UserFormValues>,
  ): Promise<boolean> {
    setSaving(true);
    setModalError('');
    try {
      const { email, fullName, department, role, status } = values;
      if (editing) {
        await updateUser(editing.id, { email, fullName, department, role, status });
      } else {
        await createUser({
          username: values.username ?? '',
          email,
          fullName,
          department: department || '',
          role,
          password: INITIAL_USER_PASSWORD,
        });
      }
      setFormOpen(false);
      reload();
      return true;
    } catch (cause) {
      setModalError(getErrorMessage(cause, 'Không lưu được tài khoản.'));
      applyApiFieldErrors(form, cause, USER_FORM_FIELDS);
      return false;
    } finally {
      setSaving(false);
    }
  }

  async function handleResetPassword(row: UserResponse) {
    setResetting(row.id);
    setError('');
    setNotice('');
    try {
      await resetUserPassword(row.id);
      setNotice(
        `Đã đặt lại mật khẩu ${row.username} về ${INITIAL_USER_PASSWORD}. Phiên cũ bị thu hồi; trạng thái khóa được giữ nguyên.`,
      );
      reload();
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không đặt lại được mật khẩu.'));
    } finally {
      setResetting(null);
    }
  }

  const columns: ColumnsType<UserResponse> = [
    {
      title: 'Tên đăng nhập',
      dataIndex: 'username',
      width: 150,
      render: (value: string) => <span className="mono-code">{value}</span>,
    },
    {
      title: 'Họ và tên',
      dataIndex: 'fullName',
      render: (value: string) => <strong>{value}</strong>,
    },
    { title: 'Email', dataIndex: 'email' },
    {
      title: 'Phòng ban',
      dataIndex: 'department',
      render: (value: string | null) => value || '—',
    },
    {
      title: 'Vai trò',
      dataIndex: 'role',
      width: 135,
      render: (role: UserRole) => <UserRoleTag role={role} />,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      width: 135,
      render: (status: UserStatus) => <UserStatusTag status={status} />,
    },
    {
      title: 'Thao tác',
      key: 'actions',
      width: 220,
      align: 'right',
      render: (_, row) => (
        <Space size={6}>
          <Button size="small" disabled={row.role === 'Admin'} onClick={() => openForm(row)}>
            Chỉnh sửa
          </Button>
          <Popconfirm
            title={`Đặt lại mật khẩu cho ${row.username}?`}
            description={`Mật khẩu mới: ${INITIAL_USER_PASSWORD}, thu hồi toàn bộ phiên cũ.`}
            okText="Đặt lại"
            cancelText="Hủy"
            onConfirm={() => void handleResetPassword(row)}
          >
            <Button
              size="small"
              icon={<KeyOutlined />}
              disabled={row.role === 'Admin' || isDemoMode || resetting !== null}
              loading={resetting === row.id}
            >
              Reset MK
            </Button>
          </Popconfirm>
        </Space>
      ),
    },
  ];

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="QUẢN TRỊ"
        title="Tài khoản"
        description={`Quản lý nhân viên và kỹ thuật viên · ${
          isDemoMode ? 'Dữ liệu minh họa' : 'Dữ liệu máy chủ'
        }`}
        actions={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => openForm(null)}>
            Thêm tài khoản
          </Button>
        }
      />

      {notice && (
        <Alert
          type="success"
          showIcon
          closable
          onClose={() => setNotice('')}
          message={notice}
          style={{ marginBottom: 16 }}
        />
      )}
      {error && (
        <Alert
          type="error"
          showIcon
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
          style={{ marginBottom: 16 }}
        />
      )}

      <div className="surface-card">
        <div className="filter-toolbar">
          <Input.Search
            aria-label="Tìm tài khoản"
            placeholder="Tìm theo tên đăng nhập, họ tên hoặc email…"
            maxLength={100}
            allowClear
            style={{ width: 300 }}
            onSearch={value => {
              setSearch(value);
              setPage(1);
            }}
          />
          <Button icon={<ReloadOutlined />} onClick={reload}>
            Làm mới
          </Button>
        </div>

        <Table<UserResponse>
          rowKey="id"
          columns={columns}
          dataSource={data?.items ?? []}
          loading={loading}
          scroll={{ x: 960 }}
          pagination={{
            current: page,
            pageSize: 10,
            total: data?.totalCount ?? 0,
            showSizeChanger: false,
            showTotal: total => `${total} tài khoản`,
            onChange: setPage,
          }}
          locale={{ emptyText: 'Chưa có tài khoản phù hợp.' }}
        />
      </div>

      <UserFormModal
        open={formOpen}
        editing={editing}
        saving={saving}
        error={modalError}
        onCancel={() => setFormOpen(false)}
        onSubmit={save}
      />
    </main>
  );
}
