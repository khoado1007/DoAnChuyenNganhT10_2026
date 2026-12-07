import { Alert, Button, Card, Table } from 'antd';
import { getMyAssets } from '../api/assets';
import { useAsyncData } from '../hooks/useAsyncData';
import type { AssignmentResponse } from '../types/assignment';

/** Hiển thị danh sách tài sản đang được cấp cho người dùng hiện tại. */
export default function MyAssets() {
  const { data: rows, loading, error, reload } = useAsyncData<AssignmentResponse[]>(
    signal => getMyAssets(signal),
    [],
    {
      initialData: [],
      resetOnError: true,
      fallbackError: 'Không tải được tài sản của bạn.',
    },
  );

  return (
    <Card
      title="Tài sản của tôi"
      style={{ marginTop: 16, minWidth: 0 }}
      extra={<Button onClick={reload}>Làm mới</Button>}
    >
      {error && <Alert type="error" showIcon message={error} />}
      <Table<AssignmentResponse>
        rowKey="id"
        dataSource={rows}
        loading={loading}
        scroll={{ x: 500 }}
        columns={[
          { title: 'Mã tài sản', dataIndex: 'assetCode' },
          { title: 'Thiết bị', dataIndex: 'assetName' },
          {
            title: 'Ngày nhận',
            dataIndex: 'assignedAt',
            render: (value: string) => new Date(value).toLocaleString('vi-VN'),
          },
        ]}
        locale={{ emptyText: 'Bạn chưa được cấp tài sản.' }}
      />
    </Card>
  );
}
