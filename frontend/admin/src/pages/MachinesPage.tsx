import { useEffect, useState } from 'react';
import {
  CustomerServiceOutlined,
  SafetyCertificateOutlined,
  ToolOutlined,
} from '@ant-design/icons';
import { Alert, Button, Empty, Skeleton } from 'antd';
import { clearSession, deviceSessions, getToken } from '../api/auth';
import { listMachines } from '../api/machines';
import type { NavigateFn } from '../hooks/usePathname';
import { parseMachineDeviceId } from '../routing';
import type { UserResponse } from '../types/auth';
import type { Machine } from '../types/machine';
import EmployeeDesktop from './EmployeeDesktop';
import LoginPage from './LoginPage';
import MachineCard from './MachineCard';
import MachineShell from './MachineShell';
import { useMachineSession } from './useMachineSession';

/** Props điều phối trang chọn máy, đăng nhập máy và desktop mô phỏng. */
export interface MachinesPageProps {
  path: string;
  navigate: NavigateFn;
  user: UserResponse | null;
  onUserChange: (user: UserResponse | null) => void;
}

/** Điều phối luồng `/machines`, `/machines/:deviceId/login` và `/machines/:deviceId/desktop`. */
export default function MachinesPage({ path, navigate, user, onUserChange }: MachinesPageProps) {
  const device = parseMachineDeviceId(path);
  const session = useMachineSession(device, navigate, onUserChange);
  const [machines, setMachines] = useState<Machine[]>([]);
  const [listStatus, setListStatus] = useState<'loading' | 'ready' | 'error'>('loading');
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setListStatus('loading');
    listMachines(controller.signal)
      .then(items => {
        if (!controller.signal.aborted) {
          setMachines(items);
          setListStatus('ready');
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setListStatus('error');
        }
      });
    return () => controller.abort();
  }, [device, attempt]);

  if (session.restoring || session.restoreError) {
    return (
      <main className="session-loading">
        {session.restoring ? (
          <p role="status">Đang kiểm tra phiên trên máy…</p>
        ) : (
          <>
            <Alert type="error" showIcon message={session.restoreError} />
            <Button onClick={session.retry}>Thử lại</Button>
          </>
        )}
      </main>
    );
  }

  if (session.profile) {
    return (
      <EmployeeDesktop
        key={session.profile.sessionId}
        initialProfile={session.profile}
        session={session}
        user={user}
        openTickets={() => navigate('/employee/tickets')}
        openPortal={target => navigate(target)}
      />
    );
  }

  const listError = listStatus === 'error' && (
    <Alert
      type="error"
      showIcon
      message="Chưa tải được danh sách máy."
      description="Kiểm tra kết nối máy chủ rồi thử tải lại."
      action={<Button onClick={() => setAttempt(value => value + 1)}>Thử lại</Button>}
      style={{ marginBottom: 16 }}
    />
  );

  if (device) {
    const machine = machines.find(item => item.id === device);
    const canReuseSignedIn = Boolean(
      user && getToken() && !deviceSessions.read() && !(machine?.locked && user.role === 'Employee'),
    );
    return (
      <LoginPage
        key={device}
        isAdminRoute={false}
        machine={{
          name: machine?.name ?? device,
          assetCode: machine?.assetCode,
          locked: machine?.locked,
        }}
        signedInEmployee={canReuseSignedIn ? user! : undefined}
        onSwitchAccount={() => {
          clearSession();
          onUserChange(null);
        }}
        onLogin={session.enter}
        onChooseMachine={() => navigate('/employee')}
        notice={
          <>
            {machine?.locked && (
              <Alert
                type="warning"
                showIcon
                message="Máy đang bị khóa bảo mật"
                description="Dữ liệu nhân viên trên máy đã được mã hóa. Chỉ tài khoản Quản trị viên hoặc Kỹ thuật viên mới có thể đăng nhập."
                style={{ marginBottom: 12 }}
              />
            )}
            {session.passwordChanged && (
              <Alert
                type="success"
                showIcon
                message="Đã đổi mật khẩu"
                description="Hãy đăng nhập lại bằng mật khẩu mới."
                style={{ marginBottom: 12 }}
              />
            )}
            {session.error && (
              <Alert type="error" showIcon message={session.error} style={{ marginBottom: 12 }} />
            )}
            {listError}
          </>
        }
      />
    );
  }

  return (
    <MachineShell
      actions={
        <>
          {user?.role === 'Employee' && (
            <Button
              icon={<CustomerServiceOutlined />}
              onClick={() => navigate('/employee/tickets')}
            >
              Yêu cầu hỗ trợ
            </Button>
          )}
          {user?.role === 'Technician' && (
            <Button icon={<ToolOutlined />} onClick={() => navigate('/technician')}>
              Cổng kỹ thuật viên
            </Button>
          )}
          {user?.role === 'Admin' && (
            <Button icon={<SafetyCertificateOutlined />} onClick={() => navigate('/admin')}>
              Cổng quản trị
            </Button>
          )}
          {!user && (
            <>
              <Button icon={<ToolOutlined />} onClick={() => navigate('/technician')}>
                Cổng kỹ thuật viên
              </Button>
              <Button
                icon={<SafetyCertificateOutlined />}
                onClick={() => navigate('/admin')}
              >
                Cổng quản trị
              </Button>
            </>
          )}
        </>
      }
    >
      <section className="machine-chooser" aria-labelledby="machine-chooser-title">
        <div className="machine-intro">
          <span className="machine-intro-eyebrow">BƯỚC 1 · CHỌN MÁY TRẠM</span>
          <h1 id="machine-chooser-title">Chọn nơi làm việc của bạn</h1>
          <p>
            Chọn máy công ty trước khi đăng nhập. Tài khoản đang hoạt động có thể dùng các máy đang
            mở; máy đang khóa bảo mật chỉ dành cho Quản trị viên hoặc Kỹ thuật viên.
          </p>
        </div>

        {listError}

        {listStatus === 'loading' && (
          <div className="machine-grid" role="status" aria-label="Đang tải danh sách máy">
            {[0, 1, 2, 3].map(index => (
              <div className="machine-card" key={index}>
                <Skeleton active paragraph={{ rows: 2 }} />
              </div>
            ))}
          </div>
        )}

        {listStatus === 'ready' &&
          (machines.length === 0 ? (
            <div className="surface-card">
              <Empty description="Chưa có máy khả dụng." />
            </div>
          ) : (
            <div className="machine-grid">
              {machines.map(machine => (
                <MachineCard
                  key={machine.id}
                  machine={machine}
                  blockedForEmployee={Boolean(
                    machine.locked && (!user || user.role === 'Employee'),
                  )}
                  onSelect={id => navigate(`/machines/${id}/login`)}
                />
              ))}
            </div>
          ))}
      </section>
    </MachineShell>
  );
}
