import { useState } from 'react';
import { Alert, Button, Card, Table } from 'antd';
import { getMachineFileDetails } from '../api/machines';
import { folderLabel, MACHINE_FILE_ACTION_LABELS } from '../constants/files';
import { useAsyncData } from '../hooks/useAsyncData';
import type { DeviceSessionRef, MachineFileDetailsResponse } from '../types/machine';
import { formatBytes, formatDateTime } from '../utils/format';

/** Props cho khối hiển thị metadata file và lịch sử thao tác file trên một máy. */
export interface MachineFileDetailsProps {
  session: DeviceSessionRef;
  revision: number;
}

/** Hiển thị hai bảng phân trang: file hiện có trên máy và lịch sử thao tác file gần đây. */
export default function MachineFileDetails({ session, revision }: MachineFileDetailsProps) {
  const [filesPage, setFilesPage] = useState(1);
  const [historyPage, setHistoryPage] = useState(1);

  const { data: details, loading, error, reload } = useAsyncData<MachineFileDetailsResponse | null>(
    signal =>
      getMachineFileDetails(session.deviceId, session.sessionId, filesPage, historyPage, signal),
    [session.deviceId, session.sessionId, filesPage, historyPage, revision],
    {
      initialData: null,
      resetOnError: true,
      fallbackError: 'Không tải được chi tiết file trên máy.',
    },
  );

  if (error) {
    return (
      <Alert
        type="error"
        showIcon
        message={error}
        action={<Button onClick={reload}>Thử lại</Button>}
      />
    );
  }

  return (
    <>
      <Card title="File trên máy" style={{ marginTop: 16 }}>
        <Table
          size="small"
          loading={loading}
          dataSource={details?.files.items.map((file, index) => ({
            ...file,
            key: `${details.files.page}-${index}`,
          }))}
          scroll={{ x: 640 }}
          locale={{ emptyText: 'Máy chưa có file' }}
          pagination={{
            current: details?.files.page ?? filesPage,
            total: details?.files.totalCount,
            pageSize: 10,
            showSizeChanger: false,
            onChange: setFilesPage,
          }}
          columns={[
            { title: 'Tên file', dataIndex: 'name' },
            { title: 'Loại', dataIndex: 'extension' },
            { title: 'Thư mục', dataIndex: 'folder', render: (value: string) => folderLabel(value) },
            {
              title: 'Dung lượng',
              dataIndex: 'sizeBytes',
              align: 'right',
              render: (value: number) => <span className="tabular-nums">{formatBytes(value)}</span>,
            },
            { title: 'Chủ sở hữu', dataIndex: 'owner' },
          ]}
        />
      </Card>

      <Card title="Lịch sử file trên máy" style={{ marginTop: 16 }}>
        <Table
          size="small"
          loading={loading}
          dataSource={details?.history.items.map((event, index) => ({
            ...event,
            key: `${details.history.page}-${index}`,
          }))}
          scroll={{ x: 640 }}
          locale={{ emptyText: 'Chưa có thay đổi file' }}
          pagination={{
            current: details?.history.page ?? historyPage,
            total: details?.history.totalCount,
            pageSize: 10,
            showSizeChanger: false,
            onChange: setHistoryPage,
          }}
          columns={[
            {
              title: 'Thời gian',
              dataIndex: 'completedAt',
              render: (value: string) => formatDateTime(value),
            },
            { title: 'Người thực hiện', dataIndex: 'owner' },
            {
              title: 'Thao tác',
              dataIndex: 'kind',
              render: (value: string) => MACHINE_FILE_ACTION_LABELS[value] ?? value,
            },
            {
              title: 'Tên file',
              dataIndex: 'fileName',
              render: (value: string | null) => value ?? 'Chưa ghi tên',
            },
          ]}
        />
      </Card>
    </>
  );
}
