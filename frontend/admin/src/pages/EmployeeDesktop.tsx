import { useState } from 'react';
import {
  CustomerServiceOutlined,
  LogoutOutlined,
  SafetyCertificateOutlined,
  ToolOutlined,
  UserOutlined,
} from '@ant-design/icons';
import { Alert, Button } from 'antd';
import { UserRoleTag } from '../components/StatusTags';
import type { UserResponse } from '../types/auth';
import type { MachineProfile } from '../types/machine';
import DesktopFiles from './DesktopFiles';
import EmployeeAccountModal from './EmployeeAccountModal';
import MachineShell from './MachineShell';
import MachineWorkspace from './MachineWorkspace';
import PasswordReminder from './PasswordReminder';
import { useDesktopFiles } from './useDesktopFiles';

/** Giao diện tối thiểu từ `useMachineSession` mà màn hình Desktop cần dùng (ISP). */
export interface EmployeeDesktopSession {
  error: string;
  leaving: boolean;
  leave: () => Promise<void>;
  returnToLogin: (message?: string) => void;
  afterPasswordChange: () => void;
}

/** Props cho màn hình làm việc Desktop sau khi đã mở phiên máy. */
export interface EmployeeDesktopProps {
  initialProfile: MachineProfile;
  session: EmployeeDesktopSession;
  user: Pick<UserResponse, 'role'> | null;
  openTickets: () => void;
  openPortal?: (path: string) => void;
}

/** Màn hình desktop mô phỏng của người dùng trên máy đã chọn (kèm nhắc đổi mật khẩu và quản lý file). */
export default function EmployeeDesktop({
  initialProfile,
  session,
  user,
  openTickets,
  openPortal,
}: EmployeeDesktopProps) {
  const [accountOpen, setAccountOpen] = useState(false);
  const files = useDesktopFiles(initialProfile, session.returnToLogin);
  const busy = session.leaving || files.busy;

  return (
    <MachineShell
      hasTaskbar
      actions={
        <>
          {user && user.role !== 'Employee' && <UserRoleTag role={user.role} />}
          <Button
            icon={<UserOutlined />}
            disabled={busy}
            onClick={() => setAccountOpen(true)}
          >
            Tài khoản
          </Button>
          {user?.role === 'Employee' && (
            <Button
              icon={<CustomerServiceOutlined />}
              disabled={busy}
              onClick={openTickets}
            >
              Yêu cầu hỗ trợ
            </Button>
          )}
          {user?.role === 'Technician' && openPortal && (
            <Button
              icon={<ToolOutlined />}
              disabled={busy}
              onClick={() => openPortal('/technician')}
            >
              Ticket được giao
            </Button>
          )}
          {user?.role === 'Admin' && openPortal && (
            <Button
              icon={<SafetyCertificateOutlined />}
              disabled={busy}
              onClick={() => openPortal('/admin')}
            >
              Cổng quản trị
            </Button>
          )}
          <Button
            icon={<LogoutOutlined />}
            disabled={busy}
            onClick={() => void session.leave()}
          >
            Đăng xuất / Đổi máy
          </Button>
        </>
      }
    >
      {(session.error || files.error) && (
        <Alert
          type="error"
          showIcon
          message={session.error || files.error}
          style={{ marginBottom: 16 }}
        />
      )}
      {user?.role === 'Employee' && (
        <PasswordReminder editing={accountOpen || busy} onChange={() => setAccountOpen(true)} />
      )}
      {accountOpen && (
        <EmployeeAccountModal
          onClose={() => setAccountOpen(false)}
          onPasswordChanged={session.afterPasswordChange}
        />
      )}
      <MachineWorkspace session={initialProfile}>
        <DesktopFiles files={files} leaving={session.leaving} onLeave={() => void session.leave()} />
      </MachineWorkspace>
    </MachineShell>
  );
}
