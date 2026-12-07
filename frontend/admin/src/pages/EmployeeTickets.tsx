import { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { Alert, Button, Card, Typography } from 'antd';
import { deviceSessions } from '../api/auth';
import { addTicketComment, createTicket, reopenTicket } from '../api/tickets';
import CreateTicketModal from '../features/tickets/CreateTicketModal';
import TicketDetailModal from '../features/tickets/TicketDetailModal';
import TicketTable from '../features/tickets/TicketTable';
import { useEmployeeAssetOptions } from '../features/tickets/useEmployeeAssetOptions';
import { useTicketDetail } from '../features/tickets/useTicketDetail';
import { useTicketList } from '../features/tickets/useTicketList';
import type { CreateTicketRequest } from '../types/ticket';
import { getErrorMessage } from '../utils/errors';

const { Paragraph } = Typography;

/** Khu vực nhân viên: gửi yêu cầu hỗ trợ, theo dõi phản hồi và yêu cầu xử lý lại khi cần. */
export default function EmployeeTickets() {
  const assetOptions = useEmployeeAssetOptions();
  const list = useTicketList();
  const modal = useTicketDetail();

  const [creating, setCreating] = useState(false);
  const [defaultAssetId, setDefaultAssetId] = useState<string | undefined>();
  const [saving, setSaving] = useState(false);
  const [createError, setCreateError] = useState('');

  const [comment, setComment] = useState('');
  const [commentBusy, setCommentBusy] = useState(false);
  const [reopenBusy, setReopenBusy] = useState(false);

  async function openDetail(id: string) {
    setComment('');
    await modal.open(id);
  }

  async function submitCreate(values: CreateTicketRequest): Promise<boolean> {
    setSaving(true);
    setCreateError('');
    try {
      const created = await createTicket({ ...values, assetId: values.assetId || null });
      setCreating(false);
      list.setNotice(`Đã gửi ${created.ticketNumber}. Bộ phận CNTT sẽ phản hồi trong ticket.`);
      list.setPage(1);
      list.reload();
      return true;
    } catch (cause) {
      setCreateError(getErrorMessage(cause, 'Không gửi được yêu cầu hỗ trợ.'));
      return false;
    } finally {
      setSaving(false);
    }
  }

  async function submitReopen() {
    if (!modal.detail) return;
    setReopenBusy(true);
    modal.setError('');
    try {
      const updated = await reopenTicket(modal.detail.id, {
        note: comment.trim() || 'Nhân viên báo sự cố chưa khắc phục dứt điểm.',
      });
      setComment('');
      modal.setDetail(updated);
      list.reload();
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không mở lại được yêu cầu hỗ trợ.'));
    } finally {
      setReopenBusy(false);
    }
  }

  async function submitComment() {
    if (!modal.detail || !comment.trim()) return;
    setCommentBusy(true);
    modal.setError('');
    try {
      await addTicketComment(modal.detail.id, { content: comment.trim() });
      setComment('');
      await modal.refreshCurrent(modal.detail.id);
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không gửi được bình luận.'));
    } finally {
      setCommentBusy(false);
    }
  }

  return (
    <>
      <Card
        title="Yêu cầu hỗ trợ"
        style={{ marginTop: 16 }}
        extra={
          <Button
            type="primary"
            icon={<PlusOutlined />}
            aria-label="Gửi yêu cầu"
            onClick={() => {
              setCreateError('');
              setDefaultAssetId(deviceSessions.read()?.deviceId);
              setCreating(true);
            }}
          >
            Gửi yêu cầu
          </Button>
        }
      >
        <Paragraph type="secondary">
          Gửi sự cố về phần cứng, phần mềm, mạng, tài khoản hoặc lưu trữ. Chỉ bạn và bộ phận CNTT
          thấy nội dung ticket của mình.
        </Paragraph>
        {list.notice && (
          <Alert
            type="success"
            showIcon
            message={list.notice}
            closable
            onClose={() => list.setNotice('')}
            style={{ marginBottom: 12 }}
          />
        )}
        {list.error && (
          <Alert
            type="error"
            showIcon
            message={list.error}
            action={<Button onClick={list.reload}>Thử lại</Button>}
            style={{ marginBottom: 12 }}
          />
        )}
        <TicketTable
          rows={list.rows}
          loading={list.loading}
          page={list.page}
          pageSize={list.pageSize}
          total={list.total}
          onPageChange={list.setPage}
          onSelectTicket={id => void openDetail(id)}
          size="small"
          scrollX={820}
          assetWidth={150}
          showTotal
          emptyText="Bạn chưa gửi yêu cầu hỗ trợ nào."
        />
      </Card>

      <CreateTicketModal
        open={creating}
        saving={saving}
        error={createError}
        assetOptions={assetOptions}
        defaultAssetId={defaultAssetId}
        onCancel={() => {
          setCreating(false);
          setCreateError('');
        }}
        onSubmit={submitCreate}
      />

      <TicketDetailModal
        mode="employee"
        detail={modal.detail}
        loading={modal.loading}
        error={modal.error}
        actionBusy={commentBusy || reopenBusy}
        commentBusy={commentBusy}
        reopenBusy={reopenBusy}
        onClose={modal.close}
        comment={comment}
        onCommentChange={setComment}
        onSubmitComment={() => void submitComment()}
        onEmployeeReopen={() => void submitReopen()}
      />
    </>
  );
}
