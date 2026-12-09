import { Alert, Progress, Tag } from 'antd';
import type { MachineProfile } from '../types/machine';

/** Props tối thiểu để hiển thị dải trạng thái hồ sơ & quota tài khoản trên máy (ISP). */
export interface ProfileQuotaStripProps {
  profile: Pick<MachineProfile, 'domainId' | 'deviceName' | 'quota'>;
  full: boolean;
}

/** Hiển thị danh tính phiên, thanh tiến độ quota số file và cảnh báo vượt hạn mức (SRP). */
export default function ProfileQuotaStrip({ profile, full }: ProfileQuotaStripProps) {
  const { quota } = profile;
  const quotaPercent =
    quota.maxFiles > 0 ? Math.min(100, Math.round((quota.usedFiles / quota.maxFiles) * 100)) : 0;

  return (
    <div className="profile-strip">
      <div className="profile-strip-head">
        <b>
          {profile.domainId} · {profile.deviceName}
        </b>
        {quota.exempt ? (
          <Tag color="blue">Miễn hạn mức quota</Tag>
        ) : (
          <Tag color={quota.overQuota || full ? 'red' : 'default'} className="tabular-nums">
            {quota.usedFiles} / {quota.maxFiles} file
          </Tag>
        )}
      </div>
      {quota.exempt ? (
        <p>Profile quản trị riêng trên máy này · Đã lưu {quota.usedFiles} file.</p>
      ) : (
        <>
          <p>
            File lưu riêng trên máy này · Quota tính chung toàn tài khoản · Đang giữ chỗ:{' '}
            {quota.reservedFiles} · Còn lại: {quota.remainingFiles}
          </p>
          <div className="profile-quota-bar">
            <Progress
              percent={quotaPercent}
              showInfo={false}
              size="small"
              strokeColor={quota.overQuota || full ? '#B91C1C' : '#0047AB'}
              aria-label="Số file đã dùng"
            />
          </div>
          {quota.overQuota && (
            <Alert
              type="warning"
              showIcon
              message="Đã vượt hạn mức quota. Hãy xóa bớt file hoặc liên hệ quản trị viên."
              style={{ marginTop: 10 }}
            />
          )}
        </>
      )}
    </div>
  );
}
