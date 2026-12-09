import type { ReactNode } from 'react';
import { DesktopOutlined } from '@ant-design/icons';
import { isDemoMode } from '../demo/mode';

/** Props cho khung giao diện không gian máy công ty. */
export interface MachineShellProps {
  actions?: ReactNode;
  hasTaskbar?: boolean;
  children: ReactNode;
}

/** Khung bao ngoài nhất quán cho luồng chọn máy và desktop mô phỏng. */
export default function MachineShell({
  actions,
  hasTaskbar = false,
  children,
}: MachineShellProps) {
  return (
    <div className={`workstation-shell${hasTaskbar ? ' has-taskbar' : ''}`}>
      <header className="workstation-topbar">
        <div className="workstation-topbar-inner">
          <div className="workstation-brand">
            <img
              className="workstation-brand-logo"
              src="/brand/stu-logo.png"
              alt="STU"
            />
            <div className="workstation-brand-text">
              <p className="workstation-brand-title">
                <DesktopOutlined aria-hidden="true" />
                <span>Không gian máy công ty</span>
              </p>
              <p className="workstation-description">
                {isDemoMode
                  ? 'Chế độ minh họa · Dữ liệu lưu tạm trong bộ nhớ trình duyệt.'
                  : 'Desktop & Documents mô phỏng · Tài liệu được lưu trên máy chủ theo từng tài khoản và máy.'}
              </p>
            </div>
          </div>
          {actions && <div className="workstation-actions">{actions}</div>}
        </div>
      </header>
      <main className="workstation-content">{children}</main>
    </div>
  );
}
