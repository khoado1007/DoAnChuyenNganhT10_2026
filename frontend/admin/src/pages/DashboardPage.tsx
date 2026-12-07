import { Alert, Button, Card, Statistic } from 'antd';
import { getDashboardSummary } from '../api/dashboard';
import type { AdminSection } from '../constants/admin-sections';
import { useAsyncData } from '../hooks/useAsyncData';
import type { DashboardSummary } from '../types/dashboard';

const METRIC_ITEMS: readonly { key: keyof DashboardSummary; label: string }[] = [
  { key: 'users', label: 'Tài khoản' },
  { key: 'assets', label: 'Thiết bị' },
  { key: 'assignedAssets', label: 'Đã cấp phát' },
  { key: 'profiles', label: 'Profile' },
];

const WORKFLOW_LINKS: readonly {
  section: AdminSection;
  title: string;
  description: string;
}[] = [
  {
    section: 'users',
    title: '01 · Tài khoản & Domain ID',
    description: 'Tạo nhân viên, phân vai trò và quản lý tài khoản.',
  },
  {
    section: 'assets',
    title: '02 · Thiết bị & cấu hình mô phỏng',
    description: 'Khai báo cấu hình và ghi nhận trách nhiệm bàn giao.',
  },
  {
    section: 'quotas',
    title: '03 · Quota theo tài khoản',
    description: 'Theo dõi số file và điều chỉnh giới hạn của từng tài khoản.',
  },
];

/** Trang tổng quan quản trị: hiển thị các chỉ số chính, lối tắt quy trình và nguyên tắc vận hành. */
export default function DashboardPage({
  navigate,
}: {
  navigate: (section: AdminSection) => void;
}) {
  const { data, error, reload } = useAsyncData<DashboardSummary | null>(
    signal => getDashboardSummary(signal),
    [],
    {
      initialData: null,
      resetOnLoad: true,
      fallbackError: 'Không tải được số liệu tổng quan.',
    },
  );

  return (
    <main className="page-content">
      <div className="page-heading">
        <div>
          <span className="eyebrow">QUẢN TRỊ HỆ THỐNG</span>
          <h1>Tổng quan</h1>
          <p className="page-description">Thiết bị, tài khoản và không gian làm việc nội bộ.</p>
        </div>
        <Button onClick={reload}>Làm mới số liệu</Button>
      </div>

      {error && <Alert type="error" message={error} />}

      <div className="metric-grid">
        {METRIC_ITEMS.map(({ key, label }) => (
          <Card key={key} loading={!data && !error}>
            <Statistic title={label} value={data?.[key] ?? '—'} />
          </Card>
        ))}
      </div>

      <div className="dashboard-workflows">
        <Card title="Quản lý không gian làm việc">
          <p>
            Quản lý tài khoản và cấu hình máy mô phỏng. Mỗi nhân viên có hồ sơ riêng trên từng máy
            và một quota chung cho tài khoản.
          </p>
          <div className="dashboard-links">
            {WORKFLOW_LINKS.map(item => (
              <button key={item.section} onClick={() => navigate(item.section)}>
                <strong>
                  {item.title}
                  <span>→</span>
                </strong>
                <small>{item.description}</small>
              </button>
            ))}
          </div>
        </Card>

        <Card title="Nguyên tắc vận hành">
          <ul className="dashboard-principles">
            <li>
              <b>Profile riêng biệt</b>
              <p>Tài liệu không đồng bộ giữa các máy.</p>
            </li>
            <li>
              <b>Quota theo số lượng file</b>
              <p>Mặc định 10 file cho mỗi nhân viên, cộng tất cả máy.</p>
            </li>
            <li>
              <b>Nhân viên đang hoạt động</b>
              <p>Được đăng nhập mọi máy đang hoạt động; không cần cấp quyền từng máy.</p>
            </li>
          </ul>
        </Card>
      </div>
    </main>
  );
}
