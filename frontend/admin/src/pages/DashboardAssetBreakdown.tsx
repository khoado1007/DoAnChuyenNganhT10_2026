import { ArrowRightOutlined, LockOutlined } from '@ant-design/icons';
import { Button, Card, Empty, Skeleton, Tag } from 'antd';
import type { DashboardSummary } from '../types/dashboard';

/** Props tối thiểu cho khối phân bổ trạng thái thiết bị trên Tổng quan (SRP + ISP). */
export interface DashboardAssetBreakdownProps {
  data: Pick<
    DashboardSummary,
    'assets' | 'availableAssets' | 'assignedAssets' | 'maintenanceAssets' | 'inactiveAssets' | 'lockedMachines'
  > | null;
  loading: boolean;
  onOpenAssets: () => void;
}

/** Hiển thị thanh tỷ lệ vòng đời thiết bị và cảnh báo máy đang bị khóa bảo mật. */
export default function DashboardAssetBreakdown({
  data,
  loading,
  onOpenAssets,
}: DashboardAssetBreakdownProps) {
  const total = data?.assets ?? 0;
  const available = data?.availableAssets ?? 0;
  const assigned = data?.assignedAssets ?? 0;
  const maintenance = data?.maintenanceAssets ?? 0;
  const inactive = data?.inactiveAssets ?? 0;
  const locked = data?.lockedMachines ?? 0;

  const segments = [
    { key: 'assigned', label: 'Đã cấp phát', count: assigned, className: 'is-assigned' },
    { key: 'available', label: 'Sẵn sàng', count: available, className: 'is-available' },
    { key: 'maintenance', label: 'Bảo trì', count: maintenance, className: 'is-maintenance' },
    { key: 'inactive', label: 'Ngừng / Vô hiệu', count: inactive, className: 'is-inactive' },
  ];

  return (
    <Card
      title="Phân bổ vòng đời thiết bị"
      extra={
        <Button type="link" size="small" onClick={onOpenAssets}>
          Danh mục <ArrowRightOutlined />
        </Button>
      }
    >
      {loading && !data ? (
        <Skeleton active paragraph={{ rows: 3 }} />
      ) : total === 0 ? (
        <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có thiết bị nào." />
      ) : (
        <>
          <div className="asset-bar" role="img" aria-label="Tỷ lệ trạng thái vòng đời thiết bị">
            {segments
              .filter(segment => segment.count > 0)
              .map(segment => (
                <span
                  key={segment.key}
                  className={`asset-bar-segment ${segment.className}`}
                  style={{ width: `${(segment.count / total) * 100}%` }}
                  title={`${segment.label}: ${segment.count}`}
                />
              ))}
          </div>

          <div className="asset-legend-grid">
            {segments.map(segment => {
              const pct = total > 0 ? Math.round((segment.count / total) * 100) : 0;
              return (
                <div className="asset-legend-item" key={segment.key}>
                  <span className={`asset-legend-dot ${segment.className}`} aria-hidden="true" />
                  <span className="asset-legend-label">{segment.label}</span>
                  <strong className="tabular-nums">
                    {segment.count} <small>({pct}%)</small>
                  </strong>
                </div>
              );
            })}
          </div>

          <div className="asset-breakdown-foot">
            <span>Trạng thái khóa bảo mật</span>
            {locked > 0 ? (
              <Tag color="red" icon={<LockOutlined />}>
                {locked} máy đang khóa
              </Tag>
            ) : (
              <Tag color="green">Tất cả máy đang mở</Tag>
            )}
          </div>
        </>
      )}
    </Card>
  );
}
