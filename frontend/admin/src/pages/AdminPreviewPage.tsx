import { lazy, Suspense, type ComponentType } from 'react';
import { Skeleton } from 'antd';
import { ADMIN_SECTION_MAP, type AdminSection } from '../constants/admin-sections';
import AdminLayout from '../layouts/AdminLayout';
import type { UserResponse } from '../types/auth';
import DashboardPage from './DashboardPage';

const AssetsPage = lazy(() => import('./AssetsPage'));
const UsersPage = lazy(() => import('./UsersPage'));
const AgentsPage = lazy(() => import('./AgentsPage'));
const QuotasPage = lazy(() => import('./QuotasPage'));
const AuditLogPage = lazy(() => import('./AuditLogPage'));
const FilesAdminPage = lazy(() => import('./FilesAdminPage'));
const TicketsPage = lazy(() => import('./TicketsPage'));

/** Bảng ánh xạ phân mục quản trị sang component tải lười (OCP, thay chuỗi ternary lồng nhau). */
const SECTION_COMPONENTS: Record<Exclude<AdminSection, 'overview'>, ComponentType> = {
  assets: AssetsPage,
  users: UsersPage,
  agents: AgentsPage,
  quotas: QuotasPage,
  'audit-log': AuditLogPage,
  'files-admin': FilesAdminPage,
  tickets: TicketsPage,
};

/** Props cho trang bao khu vực quản trị `/admin/*`. */
export interface AdminPreviewPageProps {
  user: Pick<UserResponse, 'fullName' | 'email'>;
  onLogout: () => void;
  onOpenMachines: () => void;
  section: AdminSection;
  setSection: (section: AdminSection) => void;
}

/** Điều phối nội dung từng phân mục quản trị trong khung `AdminLayout`. */
export default function AdminPreviewPage({
  user,
  onLogout,
  onOpenMachines,
  section,
  setSection,
}: AdminPreviewPageProps) {
  const ActiveSection = section === 'overview' ? null : SECTION_COMPONENTS[section];

  return (
    <AdminLayout
      user={user}
      onLogout={onLogout}
      onOpenMachines={onOpenMachines}
      section={section}
      title={ADMIN_SECTION_MAP[section].title}
      onSectionChange={setSection}
    >
      <Suspense
        fallback={
          <div className="page-content" role="status" aria-label="Đang tải trang">
            <div className="surface-card">
              <Skeleton active paragraph={{ rows: 6 }} />
            </div>
          </div>
        }
      >
        {ActiveSection ? <ActiveSection /> : <DashboardPage navigate={setSection} />}
      </Suspense>
    </AdminLayout>
  );
}
