import { useEffect, useState, type ReactNode } from 'react';
import { Alert, Button, Card, Descriptions, Tabs } from 'antd';
import { getMachineInformation } from '../api/machines';
import { MACHINE_WORKSPACE_STATUS_LABELS } from '../constants/assets';
import {
  ASSET_DETAIL_LABELS,
  displayDate,
  displayValue,
  specificationLabels,
} from '../constants/machine-information';
import type { DeviceSession } from '../types/machine';
import type { MachineInformation, Software } from '../types/machine-information';
import { getErrorMessage } from '../utils/errors';
import MachineFileDetails from './MachineFileDetails';
import MachineSoftwareTab from './MachineSoftwareTab';
import MachineSummaryCard from './MachineSummaryCard';
import RemoveSoftwareModal from './RemoveSoftwareModal';

/** Danh sách cặp `[key, label]` được đưa ra ngoài render để tránh cấp phát lặp lại. */
const DETAIL_FIELD_ENTRIES = Object.entries({
  ...ASSET_DETAIL_LABELS,
  ...specificationLabels,
}) as [keyof MachineInformation, string][];

/** Props cho vùng làm việc của máy đang mở phiên. */
export interface MachineWorkspaceProps {
  session: DeviceSession;
  children: ReactNode;
}

/** Không gian xem cấu hình, file và phần mềm của máy; mọi thao tác xóa phần mềm cần Admin xác nhận ở API. */
export default function MachineWorkspace({ session, children }: MachineWorkspaceProps) {
  const [information, setInformation] = useState<MachineInformation | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [attempt, setAttempt] = useState(0);
  const [refreshedAt, setRefreshedAt] = useState<string | null>(null);
  const [removing, setRemoving] = useState<{ item: Software; revision: string } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setRemoving(null);
    setInformation(null);
    setRefreshedAt(null);
    setLoading(true);
    setError('');
    getMachineInformation(session.deviceId, session.sessionId, controller.signal)
      .then(value => {
        if (!controller.signal.aborted) {
          setInformation(value);
          setRefreshedAt(new Date().toISOString());
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(cause, 'Không tải được cấu hình máy.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });
    return () => controller.abort();
  }, [session.deviceId, session.sessionId, attempt]);

  const reload = () => setAttempt(value => value + 1);

  return (
    <>
      <MachineSummaryCard
        session={session}
        information={information}
        refreshedAt={refreshedAt}
        loading={loading}
        refreshDisabled={Boolean(removing)}
        onRefresh={reload}
      />

      {error && (
        <Alert
          type="error"
          showIcon
          message={error}
          action={<Button onClick={reload}>Thử lại</Button>}
        />
      )}

      <Tabs
        defaultActiveKey="files"
        items={[
          { key: 'files', label: 'Desktop / Documents', children },
          {
            key: 'details',
            label: 'Chi tiết',
            destroyOnHidden: true,
            children: (
              <>
                <Card loading={loading}>
                  <Descriptions
                    bordered
                    column={{ xs: 1, sm: 1, md: 2 }}
                    items={DETAIL_FIELD_ENTRIES.map(([key, label]) => {
                      const value = information?.[key];
                      const rendered = key.endsWith('At')
                        ? displayDate(value)
                        : key === 'status'
                          ? MACHINE_WORKSPACE_STATUS_LABELS[String(value)] ?? displayValue(value)
                          : displayValue(value);
                      return { key, label, children: rendered };
                    })}
                  />
                </Card>
                <MachineFileDetails key={session.sessionId} session={session} revision={attempt} />
              </>
            ),
          },
          {
            key: 'software',
            label: 'Phần mềm',
            children: (
              <MachineSoftwareTab
                software={information?.software ?? []}
                revision={information?.revision}
                loading={loading}
                onRequestRemove={(item, revision) => setRemoving({ item, revision })}
              />
            ),
          },
        ]}
      />

      {removing && (
        <RemoveSoftwareModal
          key={`${session.sessionId}:${removing.item.id}`}
          session={session}
          item={removing.item}
          revision={removing.revision}
          onClose={() => setRemoving(null)}
          onReload={() => {
            setRemoving(null);
            reload();
          }}
          onRemoved={value => {
            setInformation(value);
            setRefreshedAt(new Date().toISOString());
            setRemoving(null);
          }}
        />
      )}
    </>
  );
}
