import { useState } from 'react';
import { Button, Card, Input, Table } from 'antd';
import { displayDate, displayValue, softwareKindLabel } from '../constants/machine-information';
import type { Software } from '../types/machine-information';

/** Props cho tab danh sách phần mềm mô phỏng trên máy. */
export interface MachineSoftwareTabProps {
  software: Software[];
  revision?: string;
  loading: boolean;
  onRequestRemove: (item: Software, revision: string) => void;
}

/** Tab xem, tìm kiếm và gửi yêu cầu Admin xác nhận xóa phần mềm trên máy. */
export default function MachineSoftwareTab({
  software,
  revision,
  loading,
  onRequestRemove,
}: MachineSoftwareTabProps) {
  const [search, setSearch] = useState('');
  const keyword = search.toLowerCase();

  const filtered = software.filter(item =>
    [item.name, item.version, item.type, softwareKindLabel(item.kind)].some(value =>
      value?.toLowerCase().includes(keyword),
    ),
  );

  return (
    <Card>
      <p>
        Danh sách do Admin quản lý · Không tính quota tài liệu. Muốn xóa, cần Admin xác nhận trên
        máy này.
      </p>
      <Input.Search
        aria-label="Tìm phần mềm"
        placeholder="Tên, phiên bản hoặc loại phần mềm"
        allowClear
        value={search}
        onChange={event => setSearch(event.target.value)}
        style={{ maxWidth: 420, marginBottom: 16 }}
      />
      <Table<Software>
        loading={loading}
        rowKey={(item, index) => item.id ?? String(index)}
        scroll={{ x: 960 }}
        pagination={{ pageSize: 10, showSizeChanger: false }}
        locale={{ emptyText: 'Chưa khai báo phần mềm' }}
        dataSource={filtered}
        columns={[
          { title: 'Tên phần mềm', dataIndex: 'name', render: displayValue },
          { title: 'Phiên bản', dataIndex: 'version', render: displayValue },
          { title: 'Phân loại', dataIndex: 'kind', render: softwareKindLabel },
          { title: 'Loại chi tiết', dataIndex: 'type', render: displayValue },
          { title: 'Lỗ hổng', dataIndex: 'vulnerabilities', render: displayValue },
          { title: 'Sử dụng gần nhất', dataIndex: 'lastUsedAt', render: displayDate },
          {
            title: 'Thao tác',
            key: 'actions',
            render: (_, item) => (
              <Button
                disabled={!item.id || !revision || loading}
                onClick={() => onRequestRemove(item, revision!)}
              >
                Yêu cầu xóa
              </Button>
            ),
          },
        ]}
      />
    </Card>
  );
}
