import { SendOutlined } from '@ant-design/icons';
import { Button, Checkbox, Divider, Input, List, Space, Tag, Typography } from 'antd';
import type { TicketComment } from '../../types/ticket';
import { formatDateTime } from '../../utils/format';

const { Text, Paragraph } = Typography;
const { TextArea } = Input;

/** Props cho khu vực danh sách trao đổi và khung gửi bình luận của ticket. */
export interface TicketCommentsSectionProps {
  comments: TicketComment[];
  comment: string;
  onCommentChange: (value: string) => void;
  onSubmit: () => void;
  busy: boolean;
  /** Bật cho Admin/Kỹ thuật viên để hiển thị và tạo ghi chú nội bộ. */
  allowInternal: boolean;
  internal?: boolean;
  onInternalChange?: (checked: boolean) => void;
  /** Khóa ô bình luận khi ticket đã đóng (`Closed`). */
  closed?: boolean;
}

/** Hiển thị danh sách bình luận và ô nhập phản hồi (hỗ trợ ghi chú nội bộ cho đội CNTT). */
export default function TicketCommentsSection({
  comments,
  comment,
  onCommentChange,
  onSubmit,
  busy,
  allowInternal,
  internal = false,
  onInternalChange,
  closed = false,
}: TicketCommentsSectionProps) {
  const visibleComments = allowInternal ? comments : comments.filter(item => !item.isInternal);

  return (
    <>
      {allowInternal ? (
        <Divider orientation="left">Trao đổi ({visibleComments.length})</Divider>
      ) : (
        <Typography.Title level={5}>Trao đổi</Typography.Title>
      )}

      <List
        dataSource={visibleComments}
        locale={{ emptyText: allowInternal ? 'Chưa có trao đổi.' : 'Chưa có phản hồi.' }}
        renderItem={item => (
          <List.Item>
            <List.Item.Meta
              title={
                allowInternal ? (
                  <Space>
                    <Text strong>{item.authorUsername}</Text>
                    {item.isInternal && <Tag color="orange">Nội bộ</Tag>}
                  </Space>
                ) : (
                  <Text strong>{item.authorUsername}</Text>
                )
              }
              description={
                <>
                  <Text type="secondary" style={{ fontSize: 12 }}>
                    {formatDateTime(item.createdAt)}
                  </Text>
                  <Paragraph style={{ margin: '4px 0 0', whiteSpace: 'pre-wrap' }}>
                    {item.content}
                  </Paragraph>
                </>
              }
            />
          </List.Item>
        )}
      />

      {closed ? (
        <Text type="secondary" style={{ display: 'block', marginTop: 8 }}>
          Yêu cầu hỗ trợ đã đóng; không thể thêm bình luận mới.
        </Text>
      ) : allowInternal ? (
        <>
          <Space.Compact style={{ width: '100%', marginTop: 8 }}>
            <TextArea
              aria-label="Nội dung bình luận"
              rows={2}
              maxLength={2000}
              value={comment}
              onChange={event => onCommentChange(event.target.value)}
              placeholder="Trả lời người tạo hoặc ghi chú xử lý"
            />
          </Space.Compact>
          <Space style={{ marginTop: 8, width: '100%', justifyContent: 'space-between' }} wrap>
            <Checkbox
              checked={internal}
              onChange={event => onInternalChange?.(event.target.checked)}
            >
              Ghi chú nội bộ (nhân viên không thấy)
            </Checkbox>
            <Button
              type="primary"
              icon={<SendOutlined />}
              aria-label="Gửi bình luận"
              loading={busy}
              disabled={!comment.trim()}
              onClick={onSubmit}
            >
              Gửi bình luận
            </Button>
          </Space>
        </>
      ) : (
        <>
          <TextArea
            aria-label="Nội dung bình luận"
            rows={2}
            maxLength={2000}
            value={comment}
            onChange={event => onCommentChange(event.target.value)}
            placeholder="Bổ sung thông tin cho bộ phận CNTT"
          />
          <Button
            type="primary"
            icon={<SendOutlined />}
            aria-label="Gửi bình luận"
            style={{ marginTop: 8 }}
            loading={busy}
            disabled={!comment.trim()}
            onClick={onSubmit}
          >
            Gửi bình luận
          </Button>
        </>
      )}
    </>
  );
}
