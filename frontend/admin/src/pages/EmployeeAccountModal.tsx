import { useEffect, useRef, useState } from 'react';
import { Alert, Button, Descriptions, Form, Input, Modal, Spin, Typography } from 'antd';
import { changePassword, clearSession, getCurrentUser, getToken } from '../api/auth';
import { isDemoMode } from '../demo/mode';
import { useAsyncData } from '../hooks/useAsyncData';
import type { ChangePasswordRequest, UserResponse } from '../types/auth';
import { getErrorMessage } from '../utils/errors';
import { modalCloseGuard } from '../utils/form';

/** Props cho modal xem thông tin tài khoản và đổi mật khẩu của nhân viên. */
export interface EmployeeAccountModalProps {
  onClose: () => void;
  onPasswordChanged: () => void;
}

/** Hiển thị hồ sơ hiện tại và biểu mẫu đổi mật khẩu (chỉ hỗ trợ trên API thật cho nhân viên). */
export default function EmployeeAccountModal({
  onClose,
  onPasswordChanged,
}: EmployeeAccountModalProps) {
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState('');
  const [form] = Form.useForm<ChangePasswordRequest>();
  const mounted = useRef(true);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  const {
    data: user,
    loading,
    error: loadError,
    reload,
  } = useAsyncData<UserResponse | null>(signal => getCurrentUser(signal), [], {
    initialData: null,
    resetOnLoad: true,
    fallbackError: 'Không tải được thông tin tài khoản.',
  });

  async function handleChangePassword(values: ChangePasswordRequest) {
    if (saving || isDemoMode) return;
    const changingToken = getToken();
    setSaving(true);
    setSaveError('');
    try {
      await changePassword(values);
      // Nếu token đã đổi trong lúc request đang chạy, không xóa nhầm phiên mới.
      if (getToken() !== changingToken) return;
      clearSession();
      if (!mounted.current) return;
      form.resetFields();
      onPasswordChanged();
    } catch (cause) {
      if (mounted.current) {
        setSaveError(getErrorMessage(cause, 'Không đổi được mật khẩu.'));
      }
    } finally {
      if (mounted.current) {
        setSaving(false);
      }
    }
  }

  const error = saveError || loadError;

  return (
    <Modal
      title="Thông tin tài khoản"
      open
      footer={null}
      onCancel={modalCloseGuard(saving, onClose)}
      closable={!saving}
      maskClosable={!saving}
      keyboard={!saving}
    >
      {loading ? (
        <Spin aria-label="Đang tải tài khoản" />
      ) : (
        <>
          {error && (
            <Alert
              type="error"
              showIcon
              message={error}
              style={{ marginBottom: 16 }}
              action={!user && <Button onClick={reload}>Thử lại</Button>}
            />
          )}
          {user && (
            <>
              <Descriptions
                column={1}
                bordered
                size="small"
                items={[
                  { key: 'name', label: 'Họ và tên', children: user.fullName },
                  { key: 'username', label: 'Tên đăng nhập', children: user.username },
                  { key: 'email', label: 'Email', children: user.email },
                  {
                    key: 'department',
                    label: 'Phòng ban',
                    children: user.department || 'Chưa khai báo',
                  },
                  {
                    key: 'status',
                    label: 'Trạng thái',
                    children: user.status === 'Active' ? 'Hoạt động' : user.status,
                  },
                ]}
              />
              <Typography.Title level={4}>Đổi mật khẩu</Typography.Title>
              <Typography.Paragraph>
                Ít nhất 8 ký tự, có chữ thường và chữ số. Đổi thành công sẽ yêu cầu đăng nhập lại
                trên các máy. Lưu tài liệu đang soạn trước khi đổi.
              </Typography.Paragraph>
              {isDemoMode && (
                <Alert type="info" message="Đổi mật khẩu chỉ có khi sử dụng API thật." />
              )}
              {user.role === 'Employee' && (
                <Form
                  form={form}
                  layout="vertical"
                  onFinish={values => void handleChangePassword(values)}
                  disabled={saving || isDemoMode}
                >
                  <Form.Item
                    name="currentPassword"
                    label="Mật khẩu hiện tại"
                    rules={[{ required: true, message: 'Nhập mật khẩu hiện tại.' }]}
                  >
                    <Input.Password maxLength={256} autoComplete="current-password" />
                  </Form.Item>
                  <Form.Item
                    name="newPassword"
                    label="Mật khẩu mới"
                    dependencies={['currentPassword']}
                    rules={[
                      { required: true, min: 8, message: 'Mật khẩu mới cần ít nhất 8 ký tự.' },
                      {
                        pattern: /(?=.*[a-z])(?=.*[0-9])/,
                        message: 'Mật khẩu cần có chữ thường và chữ số.',
                      },
                      ({ getFieldValue }) => ({
                        validator: (_, value) =>
                          !value || value !== getFieldValue('currentPassword')
                            ? Promise.resolve()
                            : Promise.reject(
                                new Error('Mật khẩu mới phải khác mật khẩu hiện tại.'),
                              ),
                      }),
                    ]}
                  >
                    <Input.Password maxLength={256} autoComplete="new-password" />
                  </Form.Item>
                  <Form.Item
                    name="confirmPassword"
                    label="Nhập lại mật khẩu mới"
                    dependencies={['newPassword']}
                    rules={[
                      { required: true, message: 'Nhập lại mật khẩu mới.' },
                      ({ getFieldValue }) => ({
                        validator: (_, value) =>
                          !value || value === getFieldValue('newPassword')
                            ? Promise.resolve()
                            : Promise.reject(new Error('Mật khẩu nhập lại không khớp.')),
                      }),
                    ]}
                  >
                    <Input.Password maxLength={256} autoComplete="new-password" />
                  </Form.Item>
                  <Button type="primary" htmlType="submit" loading={saving}>
                    Đổi mật khẩu
                  </Button>
                </Form>
              )}
            </>
          )}
        </>
      )}
    </Modal>
  );
}
