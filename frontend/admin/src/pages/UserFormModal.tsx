import { useEffect } from 'react';
import { Alert, Button, Form, Input, Modal, Select, type FormInstance } from 'antd';
import {
  ASSIGNABLE_ROLE_OPTIONS,
  INITIAL_USER_PASSWORD,
  USER_STATUS_OPTIONS,
} from '../constants/users';
import type { UserResponse, UserRole, UserStatus } from '../types/auth';
import { modalCloseGuard } from '../utils/form';

/** Giá trị biểu mẫu tạo mới hoặc chỉnh sửa tài khoản người dùng. */
export interface UserFormValues {
  username?: string;
  email: string;
  fullName: string;
  department: string;
  password?: string;
  role: UserRole;
  status: UserStatus;
}

/** Danh sách tên trường hỗ trợ gắn lỗi xác thực trả về từ API. */
export const USER_FORM_FIELDS: readonly (keyof UserFormValues)[] = [
  'username',
  'email',
  'fullName',
  'department',
  'password',
  'role',
  'status',
];

/** Props cho modal thêm mới / chỉnh sửa tài khoản. */
export interface UserFormModalProps {
  open: boolean;
  editing: UserResponse | null;
  saving: boolean;
  error: string;
  onCancel: () => void;
  onSubmit: (values: UserFormValues, form: FormInstance<UserFormValues>) => Promise<boolean>;
}

/** Biểu mẫu modal tạo mới hoặc cập nhật thông tin, vai trò, trạng thái tài khoản. */
export default function UserFormModal({
  open,
  editing,
  saving,
  error,
  onCancel,
  onSubmit,
}: UserFormModalProps) {
  const [form] = Form.useForm<UserFormValues>();

  useEffect(() => {
    if (!open) return;
    form.resetFields();
    form.setFieldsValue(editing ? { ...editing } : { role: 'Employee', status: 'Active', department: '' });
  }, [open, editing, form]);

  async function handleFinish(values: UserFormValues) {
    const saved = await onSubmit(values, form);
    if (saved) {
      form.resetFields();
    }
  }

  function handleClose() {
    form.resetFields();
    onCancel();
  }

  return (
    <Modal
      title={editing ? 'Chỉnh sửa tài khoản' : 'Thêm tài khoản'}
      open={open}
      footer={null}
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
      onCancel={modalCloseGuard(saving, handleClose)}
      destroyOnHidden
    >
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}
      <Form
        form={form}
        layout="vertical"
        onFinish={values => void handleFinish(values)}
        disabled={saving}
      >
        {!editing && (
          <Form.Item
            name="username"
            label="Tên đăng nhập"
            rules={[{ required: true, whitespace: true }]}
          >
            <Input maxLength={100} autoComplete="off" />
          </Form.Item>
        )}
        <Form.Item name="fullName" label="Họ và tên" rules={[{ required: true, whitespace: true }]}>
          <Input maxLength={200} />
        </Form.Item>
        <Form.Item name="email" label="Email" rules={[{ required: true }, { type: 'email' }]}>
          <Input maxLength={200} />
        </Form.Item>
        <Form.Item name="department" label="Phòng ban">
          <Input maxLength={100} />
        </Form.Item>
        <Form.Item name="role" label="Vai trò" rules={[{ required: true }]}>
          <Select options={ASSIGNABLE_ROLE_OPTIONS} />
        </Form.Item>
        {!editing && (
          <Alert
            style={{ marginBottom: 16 }}
            type="info"
            message={`Mật khẩu ban đầu: ${INITIAL_USER_PASSWORD}`}
            description="Nhân viên có 7 ngày từ lần đăng nhập đầu tiên để đổi mật khẩu; nhắc lại ở ngày 5, 6 và 7."
          />
        )}
        {editing && (
          <>
            <Form.Item name="status" label="Trạng thái" rules={[{ required: true }]}>
              <Select options={USER_STATUS_OPTIONS} />
            </Form.Item>
            <Alert
              style={{ marginBottom: 16 }}
              type="info"
              message="Đổi vai trò hoặc trạng thái sẽ thu hồi các phiên đăng nhập hiện tại. Tài khoản cần đăng nhập lại."
            />
          </>
        )}
        <Button type="primary" htmlType="submit" loading={saving}>
          Lưu tài khoản
        </Button>
      </Form>
    </Modal>
  );
}
