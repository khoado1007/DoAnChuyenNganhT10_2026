import { useEffect, useState } from 'react';
import { DesktopOutlined, LockOutlined } from '@ant-design/icons';
import { Alert, Button, Card, Tag } from 'antd';
import { clearSession, deviceSessions, getToken } from '../api/auth';
import { listMachines } from '../api/machines';
import type { NavigateFn } from '../hooks/usePathname';
import { parseMachineDeviceId } from '../routing';
import type { UserResponse } from '../types/auth';
import type { Machine } from '../types/machine';
import EmployeeDesktop from './EmployeeDesktop';
import LoginPage from './LoginPage';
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
      />
    );
  }

  const listError = listStatus === 'error' && (
    <Alert
      type="error"
      showIcon
      message="Chưa tải được danh sách máy."
      action={<Button onClick={() => setAttempt(value => value + 1)}>Thử lại</Button>}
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
              />
            )}
            {session.error && <Alert type="error" showIcon message={session.error} />}
            {listError}
          </>
        }
      />
    );
  }

  return (
    <MachineShell>
      <section className="machine-chooser">
        <div className="machine-intro">
          <span>WORKSTATION / 01</span>
          <h1>Chọn nơi làm việc của bạn.</h1>
          <p>
            Chọn máy trước khi đăng nhập. Tài khoản đang hoạt động có thể dùng các máy mở. Máy đang
            bị khóa bảo mật chỉ dành cho Quản trị viên hoặc Kỹ thuật viên.
          </p>
        </div>
        {listStatus === 'loading' && <p role="status">Đang tải danh sách máy…</p>}
        {listError}
        {listStatus === 'ready' &&
          (machines.length === 0 ? (
            <p role="status">Chưa có máy khả dụng.</p>
          ) : (
            <div className="machine-grid">
              {machines.map(machine => {
                const blockedForEmployee = Boolean(
                  machine.locked && (!user || user.role === 'Employee'),
                );
                return (
                  <Card
                    className="machine-card"
                    key={machine.id}
                    title={
                      <>
                        <DesktopOutlined className="machine-icon" />
                        <span>{machine.name}</span>
                      </>
                    }
                  >
                    <p>
                      {machine.assetCode} <Tag color="blue">Mô phỏng</Tag>{' '}
                      {machine.locked && (
                        <Tag color="red" icon={<LockOutlined />}>
                          Đã khóa
                        </Tag>
                      )}
                    </p>
                    <Button
                      type="primary"
                      block
                      disabled={blockedForEmployee}
                      onClick={() => navigate(`/machines/${machine.id}/login`)}
                    >
                      {blockedForEmployee ? 'Đã khóa' : 'Chọn máy →'}
                    </Button>
                    {blockedForEmployee && (
                      <Button
                        type="link"
                        block
                        onClick={() => navigate(`/machines/${machine.id}/login`)}
                      >
                        Đăng nhập quản trị →
                      </Button>
                    )}
                  </Card>
                );
              })}
            </div>
          ))}
      </section>
    </MachineShell>
  );
}
