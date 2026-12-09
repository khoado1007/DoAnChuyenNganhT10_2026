import { ArrowRightOutlined, DesktopOutlined, LockOutlined } from '@ant-design/icons';
import { Button, Tag } from 'antd';
import type { Machine } from '../types/machine';

/** Props tối thiểu để hiển thị một thẻ chọn máy trạm (SRP + ISP). */
export interface MachineCardProps {
  machine: Pick<Machine, 'id' | 'name' | 'assetCode' | 'locked'>;
  blockedForEmployee: boolean;
  onSelect: (machineId: string) => void;
}

/** Thẻ hiển thị trạng thái và nút vào máy trạm trên màn hình chọn nơi làm việc. */
export default function MachineCard({ machine, blockedForEmployee, onSelect }: MachineCardProps) {
  return (
    <article className={`machine-card${machine.locked ? ' machine-card--locked' : ''}`}>
      <div>
        <div className="machine-card-top">
          <span className="machine-icon-badge" aria-hidden="true">
            {machine.locked ? <LockOutlined /> : <DesktopOutlined />}
          </span>
          {machine.locked ? (
            <Tag color="red" icon={<LockOutlined />}>
              Đã khóa
            </Tag>
          ) : (
            <Tag color="green">Sẵn sàng</Tag>
          )}
        </div>
        <h2 className="machine-card-title">{machine.name}</h2>
        <div className="machine-card-meta">
          <span className="mono-code">{machine.assetCode}</span>
          <Tag color="blue">Mô phỏng</Tag>
        </div>
      </div>

      <div className="machine-card-actions">
        <Button
          type="primary"
          block
          disabled={blockedForEmployee}
          icon={!blockedForEmployee ? <ArrowRightOutlined /> : undefined}
          iconPosition="end"
          onClick={() => onSelect(machine.id)}
        >
          {blockedForEmployee ? 'Đang khóa bảo mật' : 'Chọn máy'}
        </Button>
        {blockedForEmployee && (
          <Button type="link" size="small" block onClick={() => onSelect(machine.id)}>
            Đăng nhập quản trị / kỹ thuật →
          </Button>
        )}
      </div>
    </article>
  );
}
