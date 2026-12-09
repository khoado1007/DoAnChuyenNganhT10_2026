import { useState, type ReactNode } from 'react';
import {
  CheckCircleOutlined,
  LockOutlined,
  LoginOutlined,
  SafetyCertificateOutlined,
  UserOutlined,
} from '@ant-design/icons';
import { Alert, Button, Form, Input, Tag, Typography } from 'antd';
import { clearSession, login } from '../api/auth';
import { ApiError } from '../api/client';
import { USER_ROLE_LABELS } from '../constants/users';
import { canUseLoginPortal } from '../routing';
import type { LoginRequest, UserResponse } from '../types/auth';
import { applyApiFieldErrors } from '../utils/form';

const { Text, Title } = Typography;
const LOGIN_FIELDS: readonly (keyof LoginRequest)[] = ['username', 'password'];

/** Props cho trang đăng nhập (dùng chung cho cổng quản trị, cổng nhân viên và đăng nhập máy). */
export interface LoginPageProps {
  onLogin: (user: UserResponse) => void | Promise<void>;
  isAdminRoute: boolean;
  machine?: { name: string; assetCode?: string; locked?: boolean };
  signedInEmployee?: UserResponse;
  onSwitchAccount?: () => void;
  onChooseMachine?: () => void;
  onNavigate?: (path: string) => void;
  notice?: ReactNode;
}

/** Hiển thị biểu mẫu đăng nhập theo ngữ cảnh cổng và chuyển hồ sơ hợp lệ về component cha. */
export default function LoginPage({
  onLogin,
  isAdminRoute,
  machine,
  signedInEmployee,
  onSwitchAccount,
  onChooseMachine,
  onNavigate,
  notice,
}: LoginPageProps) {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [form] = Form.useForm<LoginRequest>();

  async function submit(values?: LoginRequest) {
    if (loading) return;
    setLoading(true);
    setError('');
    try {
      const user = values ? await login(values) : signedInEmployee;
      if (!user) return;
      if (machine) {
        if (machine.locked && user.role === 'Employee') {
          clearSession();
          setError(
            'Máy đang bị khóa bởi Quản trị viên. Chỉ tài khoản Quản trị viên hoặc Kỹ thuật viên mới được đăng nhập.',
          );
          return;
        }
      } else if (!canUseLoginPortal(isAdminRoute, user.role)) {
        clearSession();
        setError('Tài khoản không có quyền đăng nhập tại cổng này.');
        return;
      }
      await onLogin(user);
    } catch (cause) {
      setError(
        cause instanceof ApiError
          ? cause.message
          : 'Không kết nối được máy chủ. Vui lòng thử lại.',
      );
      applyApiFieldErrors(form, cause, LOGIN_FIELDS);
    } finally {
      setLoading(false);
    }
  }

  const loginForm = (
    <>
      {error && (
        <Alert className="login-preview-alert" type="error" showIcon message={error} role="alert" />
      )}
      <Form
        form={form}
        layout="vertical"
        onFinish={values => void submit(values)}
        disabled={loading}
        requiredMark={false}
      >
        <Form.Item
          name="username"
          label={machine ? 'Domain ID' : 'Tên đăng nhập'}
          rules={[{ required: true, whitespace: true, message: 'Vui lòng nhập tên đăng nhập.' }]}
        >
          <Input autoComplete="username" autoFocus size="large" />
        </Form.Item>
        <Form.Item
          name="password"
          label="Mật khẩu"
          rules={[{ required: true, message: 'Vui lòng nhập mật khẩu.' }]}
        >
          <Input.Password autoComplete="current-password" size="large" />
        </Form.Item>
        <Button
          type="primary"
          size="large"
          htmlType="submit"
          block
          loading={loading}
          icon={<LoginOutlined aria-hidden="true" />}
        >
          {machine ? 'Đăng nhập máy' : 'Đăng nhập'}
        </Button>
      </Form>
    </>
  );

  if (isAdminRoute) {
    return (
      <main className="admin-login-page">
        <section className="admin-login-card" aria-labelledby="admin-login-title">
          <div className="admin-login-brand">
            <img src="/brand/stu-logo.png" alt="STU" />
            <span>
              IT <b>Desk</b>
            </span>
          </div>
          <span className="login-icon" aria-hidden="true">
            <SafetyCertificateOutlined />
          </span>
          <Text className="eyebrow">CỔNG QUẢN TRỊ NỘI BỘ</Text>
          <Title level={2} id="admin-login-title">
            Đăng nhập quản trị
          </Title>
          <Text className="login-intro">Truy cập bằng tài khoản quản trị được cấp.</Text>
          {loginForm}
          <div className="login-secure">
            <CheckCircleOutlined /> Chỉ dành cho quản trị viên hệ thống
          </div>
          {onNavigate && (
            <div className="login-nav-links">
              <Button type="link" size="small" onClick={() => onNavigate('/employee')}>
                ← Chọn máy / Cổng nhân viên
              </Button>
              <Button type="link" size="small" onClick={() => onNavigate('/technician')}>
                Cổng kỹ thuật viên
              </Button>
            </div>
          )}
        </section>
        <Text className="admin-login-copyright">
          © {new Date().getFullYear()} IT Desk · Quản lý CNTT nội bộ
        </Text>
      </main>
    );
  }

  const introText = signedInEmployee
    ? `Đã đăng nhập với tài khoản ${signedInEmployee.username} (${USER_ROLE_LABELS[signedInEmployee.role]}).`
    : machine?.locked
      ? 'Chỉ tài khoản Quản trị viên hoặc Kỹ thuật viên được phép đăng nhập máy đang khóa.'
      : 'Đăng nhập bằng tài khoản nội bộ hoặc quản trị được cấp.';

  return (
    <main className="login-page">
      <section className="login-brand-panel">
        <div className="brand-lockup">
          <span className="brand-mark logo-mark">
            <img className="brand-logo" src="/brand/stu-logo.png" alt="STU" />
          </span>
          <span>
            IT <b>Desk</b>
          </span>
        </div>
        <div className="login-brand-copy">
          <Text className="eyebrow inverse">CỔNG LÀM VIỆC NỘI BỘ</Text>
          <Title>{'Công nghệ vận hành\nliền mạch.'.normalize('NFC')}</Title>
          <Text className="login-subtitle">
            Quản lý thiết bị, máy trạm mô phỏng và yêu cầu hỗ trợ CNTT tại một nơi.
          </Text>
        </div>
        <Text className="login-footnote">IT Asset &amp; Service Management</Text>
      </section>

      <section className="login-form-panel">
        <div className="login-form-wrap">
          <span className="login-icon" aria-hidden="true">
            {machine?.locked ? <LockOutlined /> : <UserOutlined />}
          </span>
          <Text className="eyebrow">
            {machine?.locked ? 'KHU VỰC QUẢN TRỊ MÁY TRẠM' : 'KHU VỰC LÀM VIỆC'}
          </Text>
          <Title level={2}>{machine ? machine.name : 'Chào mừng trở lại'}</Title>
          {machine && (
            <div className="login-machine-meta">
              {machine.assetCode && <Tag className="mono-code">{machine.assetCode}</Tag>}
              {machine.locked ? (
                <Tag color="red" icon={<LockOutlined />}>
                  Đang khóa bảo mật
                </Tag>
              ) : (
                <Tag color="green">Máy sẵn sàng</Tag>
              )}
            </div>
          )}
          <Text className="login-intro">{introText}</Text>
          {notice}
          {signedInEmployee ? (
            <>
              <Button
                type="primary"
                block
                size="large"
                loading={loading}
                onClick={() => void submit()}
              >
                Mở Desktop
              </Button>
              {onSwitchAccount && (
                <div className="login-nav-links">
                  <Button type="link" disabled={loading} onClick={onSwitchAccount}>
                    Đổi tài khoản khác
                  </Button>
                </div>
              )}
            </>
          ) : (
            loginForm
          )}

          {(onChooseMachine || (!machine && onNavigate)) && (
            <div className="login-nav-links">
              {onChooseMachine && (
                <Button type="link" size="small" disabled={loading} onClick={onChooseMachine}>
                  ← Chọn máy khác
                </Button>
              )}
              {!machine && onNavigate && (
                <>
                  <Button
                    type="link"
                    size="small"
                    disabled={loading}
                    onClick={() => onNavigate('/employee')}
                  >
                    ← Chọn máy mô phỏng
                  </Button>
                  <Button
                    type="link"
                    size="small"
                    disabled={loading}
                    onClick={() => onNavigate('/admin')}
                  >
                    Cổng quản trị
                  </Button>
                </>
              )}
            </div>
          )}
        </div>
        <Text className="login-copyright">
          © {new Date().getFullYear()} IT Desk · Hệ thống quản lý CNTT nội bộ
        </Text>
      </section>
    </main>
  );
}
