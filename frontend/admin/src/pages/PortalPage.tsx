import { useState } from 'react';
import {
  ArrowRightOutlined,
  DesktopOutlined,
  KeyOutlined,
  LogoutOutlined,
} from '@ant-design/icons';
import { Button, Card, Descriptions, Space, Typography } from 'antd';
import { deviceSessions } from '../api/auth';
import PageHeader from '../components/PageHeader';
import { UserRoleTag } from '../components/StatusTags';
import type { UserResponse } from '../types/auth';
import EmployeeAccountModal from './EmployeeAccountModal';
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
  const [accountOpen, setAccountOpen] = useState(false);
  const saved = deviceSessions.read();
  const machinePath = saved ? `/machines/${saved.deviceId}/desktop` : '/employee';
  const isEmployee = user.role === 'Employee';

  return (
    <div className="portal-shell">
      <header className="portal-topbar">
        <div className="portal-topbar-inner">
          <div className="portal-brand">
            <img src="/brand/stu-logo.png" alt="STU" />
            <span>
              IT <b>Desk</b>
              <small>{isEmployee ? 'CỔNG NHÂN VIÊN' : 'CỔNG KỸ THUẬT VIÊN'}</small>
            </span>
          </div>
          <Space wrap>
            <Button icon={<KeyOutlined />} onClick={() => setAccountOpen(true)}>
              Đổi mật khẩu
            </Button>
            <Button icon={<LogoutOutlined />} onClick={onLogout}>
              Đăng xuất
            </Button>
          </Space>
        </div>
      </header>

      <main className="portal-content">
        <PageHeader
          eyebrow={isEmployee ? 'KHÔNG GIAN CÁ NHÂN' : 'HỖ TRỢ KỸ THUẬT'}
          title={isEmployee ? 'Cổng nhân viên' : 'Cổng kỹ thuật viên'}
          description={
            isEmployee
              ? 'Theo dõi tài sản được bàn giao, gửi yêu cầu hỗ trợ và truy cập máy làm việc.'
              : 'Tiếp nhận, xử lý yêu cầu hỗ trợ được phân công và kiểm tra máy trạm mô phỏng.'
          }
        />

        <div className="portal-overview-grid">
          <Card title="Hồ sơ của tôi">
            <Descriptions
              size="small"
              column={1}
              items={[
                { key: 'name', label: 'Họ và tên', children: <strong>{user.fullName}</strong> },
                {
                  key: 'username',
                  label: 'Tên đăng nhập',
                  children: <span className="mono-code">{user.username}</span>,
                },
                { key: 'email', label: 'Email', children: user.email },
                {
                  key: 'department',
                  label: 'Phòng ban',
                  children: user.department || 'Chưa cập nhật',
                },
                {
                  key: 'role',
                  label: 'Vai trò',
                  children: <UserRoleTag role={user.role} />,
                },
              ]}
            />
          </Card>

          <Card
            className="portal-cta-card"
            title={isEmployee ? 'Máy làm việc của tôi' : 'Máy làm việc mô phỏng'}
          >
            <Typography.Paragraph type="secondary" style={{ marginBottom: 0 }}>
              {isEmployee ? (
                <>
                  {saved
                    ? 'Phiên làm việc trên máy đã chọn đang mở. '
                    : 'Chọn máy công ty để mở Desktop và Documents của bạn. '}
                  Tài liệu lưu riêng theo từng máy; hạn mức quota tính chung cho toàn tài khoản.
                </>
              ) : (
                'Kỹ thuật viên có thể đăng nhập máy trạm (kể cả máy đang khóa bảo mật) để kiểm tra cấu hình và hỗ trợ xử lý sự cố.'
              )}
            </Typography.Paragraph>
            <div>
              <Button
                type="primary"
                icon={<DesktopOutlined />}
                href={machinePath}
                onClick={event => {
                  if (!event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey) {
                    event.preventDefault();
                    navigate(machinePath);
                  }
                }}
              >
                {saved
                  ? 'Trở về Desktop'
                  : isEmployee
                    ? 'Chọn máy làm việc'
                    : 'Chọn máy mô phỏng'}{' '}
                <ArrowRightOutlined />
              </Button>
            </div>
          </Card>
        </div>

        {isEmployee ? (
          <>
            <MyAssets />
            <EmployeeTickets />
          </>
        ) : (
          <TechnicianTickets />
        )}

        {accountOpen && (
          <EmployeeAccountModal
            onClose={() => setAccountOpen(false)}
            onPasswordChanged={() => {
              setAccountOpen(false);
              onLogout();
            }}
          />
        )}
      </main>
    </div>
  );
}
