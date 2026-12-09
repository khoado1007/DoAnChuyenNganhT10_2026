import { UndoOutlined } from '@ant-design/icons';
import { Alert, Button, Descriptions, Divider, Modal, Popconfirm, Space, Spin, Tag, Typography } from 'antd';
import type { ReactNode } from 'react';
import { TicketPriorityTag, TicketStatusTag } from '../../components/StatusTags';
import { categoryLabel } from '../../constants/tickets';
import type { TicketDetail } from '../../types/ticket';
import { modalCloseGuard } from '../../utils/form';
import { formatDateTime } from '../../utils/format';
import TicketCommentsSection from './TicketCommentsSection';
import TicketHistoryList from './TicketHistoryList';

const { Text, Paragraph } = Typography;

/** Chế độ hiển thị modal chi tiết ticket tương ứng với vai trò hiện tại. */
export type TicketDetailMode = 'employee' | 'staff';

/** Props dùng chung cho modal chi tiết yêu cầu hỗ trợ. */
export interface TicketDetailModalProps {
  mode: TicketDetailMode;
  detail: TicketDetail | null;
  loading: boolean;
  error: string;
  actionBusy: boolean;
  onClose: () => void;
  comment: string;
  onCommentChange: (value: string) => void;
  onSubmitComment: () => void;
  commentBusy?: boolean;
  /** Chỉ dùng cho chế độ `staff` (Admin / Kỹ thuật viên). */
  internal?: boolean;
  onInternalChange?: (checked: boolean) => void;
  /** Chỉ dùng cho chế độ `employee` khi ticket ở trạng thái `Resolved`. */
  onEmployeeReopen?: () => void;
  reopenBusy?: boolean;
  /** Khối phân công tùy chọn hiển thị ngay dưới bảng mô tả (dành cho Admin). */
  assignSlot?: ReactNode;
  /** Khối chuyển trạng thái tùy chọn hiển thị cuối modal (dành cho Admin / Kỹ thuật viên). */
  actionSlot?: ReactNode;
}

/**
 * Modal xem và xử lý chi tiết ticket dùng chung cho Employee, Technician và Admin.
 * - Giữ modal mở khi `Boolean(error)` để người dùng thấy thông báo lỗi tải chi tiết (xóa lỗi khi đóng).
 * - Khóa nút Đóng ở footer và hành động hủy modal khi đang chạy `actionBusy`.
 */
export default function TicketDetailModal({
  mode,
  detail,
  loading,
  error,
  actionBusy,
  onClose,
  comment,
  onCommentChange,
  onSubmitComment,
  commentBusy,
  internal,
  onInternalChange,
  onEmployeeReopen,
  reopenBusy = false,
  assignSlot,
  actionSlot,
}: TicketDetailModalProps) {
  const isStaff = mode === 'staff';
  const handleClose = modalCloseGuard(actionBusy, onClose);

  return (
    <Modal
      open={loading || Boolean(detail) || Boolean(error)}
      title={detail ? `${detail.ticketNumber} · ${detail.title}` : 'Chi tiết yêu cầu'}
      width={isStaff ? 820 : 780}
      closable={!actionBusy}
      maskClosable={!actionBusy}
      keyboard={!actionBusy}
      onCancel={handleClose}
      footer={
        <Button disabled={actionBusy} onClick={handleClose}>
          Đóng
        </Button>
      }
      destroyOnHidden
    >
      {loading && (
        <div style={{ textAlign: 'center', padding: 32 }}>
          <Spin />
          <p>Đang tải chi tiết…</p>
        </div>
      )}
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}

      {detail && isStaff && (
        <>
          <Descriptions
            column={2}
            size="small"
            bordered
            items={[
              {
                key: 'status',
                label: 'Trạng thái',
                children: <TicketStatusTag status={detail.status} />,
              },
              {
                key: 'priority',
                label: 'Ưu tiên',
                children: <TicketPriorityTag priority={detail.priority} />,
              },
              {
                key: 'category',
                label: 'Danh mục',
                children: categoryLabel(detail.category),
              },
              {
                key: 'createdBy',
                label: 'Người tạo',
                children: detail.createdByName,
              },
              {
                key: 'createdAt',
                label: 'Ngày tạo',
                children: formatDateTime(detail.createdAt),
              },
              {
                key: 'updatedAt',
                label: 'Cập nhật',
                children: formatDateTime(detail.updatedAt ?? detail.createdAt),
              },
              {
                key: 'assignee',
                label: 'Người xử lý',
                children: detail.assignedToName ?? 'Chưa phân công',
              },
              {
                key: 'asset',
                label: 'Thiết bị liên quan',
                children: detail.assetCode
                  ? `${detail.assetCode} · ${detail.assetName ?? ''}`
                  : 'Không gắn thiết bị',
              },
              {
                key: 'resolvedAt',
                label: 'Hoàn tất lúc',
                children: detail.resolvedAt ? formatDateTime(detail.resolvedAt) : '—',
              },
            ]}
          />

          {assignSlot}

          <Divider orientation="left">Nội dung yêu cầu</Divider>
          <Paragraph style={{ whiteSpace: 'pre-wrap', marginBottom: 0 }}>
            {detail.description}
          </Paragraph>
          {detail.resolution && (
            <Alert
              style={{ marginTop: 16 }}
              type="success"
              message="Kết quả xử lý"
              description={detail.resolution}
            />
          )}

          <TicketCommentsSection
            comments={detail.comments}
            comment={comment}
            onCommentChange={onCommentChange}
            onSubmit={onSubmitComment}
            busy={commentBusy ?? actionBusy}
            allowInternal
            internal={internal}
            onInternalChange={onInternalChange}
            closed={detail.status === 'Closed'}
          />

          <TicketHistoryList history={detail.history} />

          {actionSlot}
        </>
      )}

      {detail && !isStaff && (
        <>
          <Space wrap style={{ marginBottom: 12 }}>
            <TicketStatusTag status={detail.status} />
            <TicketPriorityTag priority={detail.priority} prefixed />
            {detail.assetCode && (
              <Tag color="blue">
                {detail.assetCode}
                {detail.assetName ? ` · ${detail.assetName}` : ''}
              </Tag>
            )}
            <Text type="secondary">
              {categoryLabel(detail.category)} · Gửi lúc {formatDateTime(detail.createdAt)}
            </Text>
          </Space>
          <Paragraph style={{ whiteSpace: 'pre-wrap' }}>{detail.description}</Paragraph>
          {detail.resolution && (
            <Alert
              type="success"
              message="Kết quả xử lý"
              description={detail.resolution}
              style={{ marginBottom: 12 }}
              action={
                detail.status === 'Resolved' &&
                onEmployeeReopen && (
                  <Popconfirm
                    title="Mở lại yêu cầu hỗ trợ để xử lý tiếp?"
                    okText="Mở lại"
                    cancelText="Hủy"
                    onConfirm={onEmployeeReopen}
                  >
                    <Button size="small" icon={<UndoOutlined />} loading={reopenBusy}>
                      Yêu cầu xử lý lại
                    </Button>
                  </Popconfirm>
                )
              }
            />
          )}

          <TicketCommentsSection
            comments={detail.comments}
            comment={comment}
            onCommentChange={onCommentChange}
            onSubmit={onSubmitComment}
            busy={commentBusy ?? actionBusy}
            allowInternal={false}
            closed={detail.status === 'Closed'}
          />
        </>
      )}
    </Modal>
  );
}
