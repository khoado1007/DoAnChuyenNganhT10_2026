import { Button, Card, Descriptions, Typography } from 'antd';
import { deviceSessions } from '../api/auth';
import { USER_ROLE_LABELS } from '../constants/users';
import type { UserResponse } from '../types/auth';
import EmployeeTickets from './EmployeeTickets';
import MyAssets from './MyAssets';
import TechnicianTickets from './TechnicianTickets';

/** Props tối thiểu cho cổng thông tin nhân viên / kỹ thuật viên (ISP). */
export interface PortalPageProps {
  user: Pick<UserResponse, 'fullName' | 'username' | 'email' | 'department' | 'role'>;
  onLogout: () => void;
  navigate: (path: string) => void;
}

/** Hiển thị hồ sơ cá nhân và các khu vực chức năng tương ứng vai trò Employee / Technician. */
export default function PortalPage({ user, onLogout, navigate }: PortalPageProps) {
  const saved = deviceSessions.read();
  const machinePath = saved ? `/machines/${saved.deviceId}/desktop` : '/employee';

  return (
    <main className="page-content" style={{ maxWidth: 1000, margin: '0 auto' }}>
      <div className="portal-brand">
        <img src="/brand/stu-logo.png" alt="STU" />
        <span>
          IT <b>Desk</b>
          <small>HỆ THỐNG QUẢN LÝ CNTT</small>
        </span>
      </div>
      <div className="page-heading">
        <Typography.Title level={1}>
          {user.role === 'Employee' ? 'Cổng nhân viên' : 'Cổng kỹ thuật viên'}
        </Typography.Title>
        <Button onClick={onLogout}>Đăng xuất</Button>
      </div>

      <Card title="Hồ sơ của tôi">
        <Descriptions
          column={1}
          items={[
            { key: 'name', label: 'Họ và tên', children: user.fullName },
            { key: 'username', label: 'Tên đăng nhập', children: user.username },
            { key: 'email', label: 'Email', children: user.email },
            {
              key: 'department',
              label: 'Phòng ban',
              children: user.department || 'Chưa cập nhật',
            },
            { key: 'role', label: 'Vai trò', children: USER_ROLE_LABELS[user.role] },
          ]}
        />
      </Card>

      {user.role === 'Employee' && (
        <>
          <Card title="Máy làm việc của tôi" style={{ marginTop: 16 }}>
            <Typography.Paragraph>
              {saved
                ? 'Phiên làm việc trên máy đã chọn đang mở.'
                : 'Chọn máy công ty để mở Desktop và Documents của bạn.'}{' '}
              Tài liệu của bạn nằm trên máy đã lưu. Quota được tính chung cho tài khoản trên tất cả
              máy.
            </Typography.Paragraph>
            <Button
              type="primary"
              href={machinePath}
              onClick={event => {
                if (!event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey) {
                  event.preventDefault();
                  navigate(machinePath);
                }
              }}
            >
              {saved ? 'Trở về Desktop' : 'Chọn máy làm việc'}
            </Button>
          </Card>
          <MyAssets />
          <EmployeeTickets />
        </>
      )}

      {user.role === 'Technician' && <TechnicianTickets />}
    </main>
  );
}
