import type { ReactNode } from 'react';
import {
  ArrowRightOutlined,
  CloudServerOutlined,
  CustomerServiceOutlined,
  LaptopOutlined,
  ReloadOutlined,
  TeamOutlined,
} from '@ant-design/icons';
import { Alert, Button, Card, Skeleton } from 'antd';
import { getDashboardSummary } from '../api/dashboard';
import PageHeader from '../components/PageHeader';
import type { AdminSection } from '../constants/admin-sections';
import { useAsyncData } from '../hooks/useAsyncData';
import type { DashboardSummary } from '../types/dashboard';
import DashboardAssetBreakdown from './DashboardAssetBreakdown';
import DashboardRecentTickets from './DashboardRecentTickets';

const WORKFLOW_LINKS: readonly {
  section: AdminSection;
  title: string;
  description: string;
}[] = [
  {
    section: 'users',
    title: '01 · Tài khoản & Domain ID',
    description: 'Tạo nhân viên, phân vai trò và quản lý trạng thái truy cập.',
  },
  {
    section: 'assets',
    title: '02 · Thiết bị & cấu hình mô phỏng',
    description: 'Khai báo cấu hình máy trạm, bàn giao và khóa bảo mật khi cần.',
  },
  {
    section: 'quotas',
    title: '03 · Quota theo tài khoản',
    description: 'Theo dõi số lượng file và điều chỉnh hạn mức của từng tài khoản.',
  },
  {
    section: 'audit-log',
    title: '04 · Nhật ký kiểm toán',
    description: 'Tra cứu ai đã thao tác file, khóa máy, cấp phát hay đổi quota.',
  },
];

interface MetricCardSpec {
  key: string;
  label: string;
  value: number | undefined;
  sublabel: string;
  section: AdminSection;
  tone: 'blue' | 'slate' | 'green' | 'amber';
  alert?: boolean;
  icon: ReactNode;
}

/** Trang tổng quan quản trị: hiển thị chỉ số vận hành ITAM + ITSM, phân bổ thiết bị và ticket cần xử lý. */
export default function DashboardPage({
  navigate,
}: {
  navigate: (section: AdminSection) => void;
}) {
  const { data, loading, error, reload } = useAsyncData<DashboardSummary | null>(
    signal => getDashboardSummary(signal),
    [],
    {
      initialData: null,
      resetOnLoad: true,
      fallbackError: 'Không tải được số liệu tổng quan.',
    },
  );

  const openTickets = data?.openTickets ?? 0;
  const unassignedTickets = data?.unassignedTickets ?? 0;
  const lockedMachines = data?.lockedMachines ?? 0;
  const nearQuotaAccounts = data?.nearQuotaAccounts ?? 0;

  const metrics: MetricCardSpec[] = [
    {
      key: 'openTickets',
      label: 'Yêu cầu đang mở',
      value: data?.openTickets,
      sublabel:
        unassignedTickets > 0
          ? `${unassignedTickets} chưa phân công`
          : openTickets > 0
            ? 'Đã phân công đầy đủ'
            : 'Không có tồn đọng',
      section: 'tickets',
      tone: unassignedTickets > 0 ? 'amber' : 'green',
      alert: unassignedTickets > 0,
      icon: <CustomerServiceOutlined />,
    },
    {
      key: 'assets',
      label: 'Thiết bị',
      value: data?.assets,
      sublabel:
        lockedMachines > 0
          ? `${data?.assignedAssets ?? 0} đã giao · ${lockedMachines} đang khóa`
          : `${data?.assignedAssets ?? 0} đã cấp phát`,
      section: 'assets',
      tone: 'slate',
      alert: lockedMachines > 0,
      icon: <LaptopOutlined />,
    },
    {
      key: 'profiles',
      label: 'Profile máy trạm',
      value: data?.profiles,
      sublabel:
        nearQuotaAccounts > 0
          ? `${nearQuotaAccounts} tài khoản ≥ 80% quota`
          : 'Hạn mức quota ổn định',
      section: 'quotas',
      tone: nearQuotaAccounts > 0 ? 'amber' : 'blue',
      alert: nearQuotaAccounts > 0,
      icon: <CloudServerOutlined />,
    },
    {
      key: 'users',
      label: 'Tài khoản',
      value: data?.users,
      sublabel: 'Quản lý nhân viên & kỹ thuật',
      section: 'users',
      tone: 'blue',
      icon: <TeamOutlined />,
    },
  ];

  return (
    <main className="page-content">
      <PageHeader
        eyebrow="KHÔNG GIAN LÀM VIỆC"
        title="Tổng quan"
        description="Theo dõi trực tiếp tình trạng thiết bị, yêu cầu hỗ trợ, khóa bảo mật và hạn mức quota."
        actions={
          <Button icon={<ReloadOutlined />} loading={loading} onClick={reload}>
            Làm mới số liệu
          </Button>
        }
      />

      {error && (
        <Alert
          type="error"
          showIcon
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
          style={{ marginBottom: 16 }}
        />
      )}

      <div className="metric-grid">
        {metrics.map(item => (
          <button
            type="button"
            className="metric-card"
            key={item.key}
            onClick={() => navigate(item.section)}
          >
            <div className="metric-card-head">
              <span className="metric-label">{item.label}</span>
              <span className={`metric-icon ${item.tone}`} aria-hidden="true">
                {item.icon}
              </span>
            </div>
            {!data && !error ? (
              <Skeleton.Input active size="small" style={{ width: 72, height: 32 }} />
            ) : (
              <div className="metric-value">{item.value ?? '—'}</div>
            )}
            <div className={`metric-foot${item.alert ? ' is-alert' : ''}`}>
              <span>{item.sublabel}</span>
              <ArrowRightOutlined aria-hidden="true" />
            </div>
          </button>
        ))}
      </div>

      <div className="dashboard-workflows">
        <DashboardRecentTickets
          tickets={data?.recentOpenTickets}
          openCount={openTickets}
          loading={loading}
          onOpenTickets={() => navigate('tickets')}
        />
        <DashboardAssetBreakdown
          data={data}
          loading={loading}
          onOpenAssets={() => navigate('assets')}
        />
      </div>

      <div className="dashboard-workflows">
        <Card title="Lối tắt vận hành">
          <div className="dashboard-links" style={{ marginTop: 0 }}>
            {WORKFLOW_LINKS.map(item => (
              <button type="button" key={item.section} onClick={() => navigate(item.section)}>
                <strong>
                  <span>{item.title}</span>
                  <ArrowRightOutlined aria-hidden="true" />
                </strong>
                <small>{item.description}</small>
              </button>
            ))}
          </div>
        </Card>

        <Card title="Nguyên tắc vận hành">
          <ul className="dashboard-principles">
            <li>
              <b>Profile riêng biệt theo máy</b>
              <p>Tài liệu lưu riêng trên từng máy trạm, không tự động đồng bộ chéo giữa các máy.</p>
            </li>
            <li>
              <b>Quota theo số lượng file</b>
              <p>Mặc định 10 file cho mỗi nhân viên, tính tổng trên tất cả máy đang sử dụng.</p>
            </li>
            <li>
              <b>Quyền riêng tư & truy vết</b>
              <p>Admin theo dõi metadata và nhật ký kiểm toán tập trung, không đọc nội dung tệp cá nhân.</p>
            </li>
          </ul>
        </Card>
      </div>
    </main>
  );
}
