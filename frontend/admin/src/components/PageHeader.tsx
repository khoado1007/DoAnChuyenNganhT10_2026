import type { ReactNode } from 'react';

/** Props cho khối tiêu đề đầu trang dùng chung giữa các màn hình Quản trị và Cổng người dùng (SRP). */
export interface PageHeaderProps {
  eyebrow: string;
  title: string;
  description?: ReactNode;
  actions?: ReactNode;
}

/** Hiển thị tiêu đề đầu trang chuẩn: nhãn ngữ cảnh, tiêu đề chính, mô tả ngắn và cụm thao tác. */
export default function PageHeader({ eyebrow, title, description, actions }: PageHeaderProps) {
  return (
    <div className="page-heading">
      <div>
        <span className="eyebrow">{eyebrow}</span>
        <h1>{title}</h1>
        {description && <p className="page-description">{description}</p>}
      </div>
      {actions}
    </div>
  );
}
