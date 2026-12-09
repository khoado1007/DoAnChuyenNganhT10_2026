import { ReloadOutlined } from '@ant-design/icons';
import { Button, Card, Progress, Tag } from 'antd';
import { displayDate, displayValue } from '../constants/machine-information';
import type { DeviceSession } from '../types/machine';
import type { MachineInformation } from '../types/machine-information';

/** Props cho thẻ tóm tắt cấu hình máy đang sử dụng. */
export interface MachineSummaryCardProps {
  session: Pick<DeviceSession, 'deviceName' | 'domainId'>;
  information: MachineInformation | null;
  refreshedAt: string | null;
  loading: boolean;
  refreshDisabled: boolean;
  onRefresh: () => void;
}

/** Hiển thị thẻ tổng quan nhanh thông số ổ đĩa, RAM, CPU, hệ điều hành và mã hóa ổ đĩa. */
export default function MachineSummaryCard({
  session,
  information,
  refreshedAt,
  loading,
  refreshDisabled,
  onRefresh,
}: MachineSummaryCardProps) {
  const hasDiskInfo = information?.diskFreeGb != null && information?.diskTotalGb != null;

  return (
    <Card
      className="machine-summary"
      title="Máy đang sử dụng"
      extra={
        <Button
          icon={<ReloadOutlined />}
          loading={loading}
          disabled={refreshDisabled}
          onClick={onRefresh}
        >
          Làm mới thông tin
        </Button>
      }
      style={{ marginBottom: 16 }}
    >
      <div className="machine-summary-header">
        <strong>{session.deviceName}</strong>
        <Tag color="blue">Mô phỏng</Tag>
        {information?.assetCode && <span className="mono-code">{information.assetCode}</span>}
      </div>
      <p className="machine-summary-sub">Tài khoản phiên: {session.domainId}</p>
      <p className="machine-summary-note">
        Cấu hình do quản trị khai báo; không phản ánh trạng thái online của máy thật.
      </p>

      <div className="machine-summary-grid">
        <section className="machine-summary-metric">
          <span>Ổ đĩa còn trống / tổng</span>
          <strong>
            {hasDiskInfo
              ? `${information!.diskFreeGb} / ${information!.diskTotalGb} GB`
              : 'Chưa khai báo'}
          </strong>
          {hasDiskInfo && information!.diskTotalGb! > 0 && (
            <Progress
              percent={Math.round((information!.diskFreeGb! / information!.diskTotalGb!) * 100)}
              showInfo={false}
              size="small"
              strokeColor="#0047AB"
              aria-label="Tỷ lệ dung lượng ổ đĩa còn trống"
              style={{ marginTop: 6 }}
            />
          )}
        </section>
        <section className="machine-summary-metric">
          <span>Bộ nhớ RAM</span>
          <strong>
            {information?.memoryGb == null ? 'Chưa khai báo' : `${information.memoryGb} GB`}
          </strong>
        </section>
        <section className="machine-summary-metric">
          <span>Bộ xử lý</span>
          <strong>{displayValue(information?.processor)}</strong>
        </section>
        <section className="machine-summary-metric">
          <span>Hệ điều hành</span>
          <strong>{displayValue(information?.operatingSystem)}</strong>
        </section>
        <section className="machine-summary-metric">
          <span>Mã hóa ổ đĩa</span>
          <strong>{displayValue(information?.diskEncryption)}</strong>
        </section>
        <section className="machine-summary-metric">
          <span>Làm mới gần nhất</span>
          <strong>{displayDate(refreshedAt)}</strong>
        </section>
      </div>
    </Card>
  );
}
