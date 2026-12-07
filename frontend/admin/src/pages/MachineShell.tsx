import type { ReactNode } from 'react';
import { DesktopOutlined } from '@ant-design/icons';
import { Space, Typography } from 'antd';
import { isDemoMode } from '../demo/mode';

/** Props cho khung giao diện không gian máy công ty. */
export interface MachineShellProps {
  actions?: ReactNode;
  children: ReactNode;
}

/** Khung bao ngoài riêng biệt cho luồng chọn máy và desktop mô phỏng. */
export default function MachineShell({ actions, children }: MachineShellProps) {
  return (
    <main className={`workstation-shell ${actions ? 'has-session' : ''}`}>
      <Space
        className="workstation-header"
        wrap
        style={{ width: '100%', justifyContent: 'space-between' }}
      >
        <Typography.Title level={2}>
          <DesktopOutlined /> Không gian máy công ty
        </Typography.Title>
        {actions && <Space wrap>{actions}</Space>}
      </Space>
      <Typography.Paragraph className="workstation-description">
        {isDemoMode
          ? 'Dữ liệu minh họa trong bộ nhớ trình duyệt.'
          : 'Desktop/Documents mô phỏng · Tài liệu được lưu trên máy chủ theo từng tài khoản và máy.'}
      </Typography.Paragraph>
      {children}
    </main>
  );
}
