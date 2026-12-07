import { useState } from 'react';
import { Alert, Button, Input, Popconfirm, Space, Table, Typography, type FormInstance } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { createUser, listUsers, resetUserPassword, updateUser } from '../api/users';
import { UserStatusTag } from '../components/StatusTags';
import { INITIAL_USER_PASSWORD, USER_ROLE_LABELS } from '../constants/users';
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
        `Đã reset ${row.username} về ${INITIAL_USER_PASSWORD}. Phiên cũ bị thu hồi; trạng thái khóa được giữ nguyên.`,
      );
      reload();
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không đặt lại được mật khẩu.'));
    } finally {
      setResetting(null);
    }
  }

  const columns: ColumnsType<UserResponse> = [
    { title: 'Tên đăng nhập', dataIndex: 'username' },
    { title: 'Họ và tên', dataIndex: 'fullName' },
    { title: 'Email', dataIndex: 'email' },
    { title: 'Phòng ban', dataIndex: 'department' },
    {
      title: 'Vai trò',
      dataIndex: 'role',
      render: (role: UserRole) => USER_ROLE_LABELS[role],
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      render: (status: UserStatus) => <UserStatusTag status={status} />,
    },
    {
      title: 'Thao tác',
      key: 'actions',
      render: (_, row) => (
        <Space wrap>
          <Button disabled={row.role === 'Admin'} onClick={() => openForm(row)}>
            Chỉnh sửa
          </Button>
          <Popconfirm
            title={`Reset mật khẩu ${row.username}?`}
            description={`Mật khẩu mới: ${INITIAL_USER_PASSWORD}, thu hồi phiên cũ. Không tự mở khóa tài khoản.`}
            okText="Reset"
            cancelText="Hủy"
            onConfirm={() => void handleResetPassword(row)}
          >
            <Button
              disabled={row.role === 'Admin' || isDemoMode || resetting !== null}
              loading={resetting === row.id}
            >
              Reset mật khẩu
            </Button>
          </Popconfirm>
        </Space>
      ),
    },
  ];

  return (
    <main className="page-content">
      <div className="page-heading">
        <div>
          <Typography.Title level={1}>Tài khoản</Typography.Title>
          <Typography.Text>
            Quản lý nhân viên và kỹ thuật viên ·{' '}
            {isDemoMode ? 'Dữ liệu demo' : 'Dữ liệu từ máy chủ'}
          </Typography.Text>
        </div>
        <Button type="primary" onClick={() => openForm(null)}>
          Thêm tài khoản
        </Button>
      </div>

      {notice && <Alert type="success" showIcon message={notice} style={{ marginBottom: 16 }} />}
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 16 }} />}

      <Space style={{ marginBottom: 16 }} wrap>
        <Input.Search
          aria-label="Tìm tài khoản"
          placeholder="Tên, email, họ tên"
          maxLength={100}
          allowClear
          onSearch={value => {
            setSearch(value);
            setPage(1);
          }}
        />
        <Button onClick={reload}>Làm mới</Button>
      </Space>

      <Table<UserResponse>
        rowKey="id"
        columns={columns}
        dataSource={data?.items ?? []}
        loading={loading}
        scroll={{ x: 1000 }}
        pagination={{
          current: page,
          pageSize: 10,
          total: data?.totalCount ?? 0,
          showSizeChanger: false,
          onChange: setPage,
        }}
        locale={{ emptyText: 'Chưa có tài khoản phù hợp' }}
      />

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
