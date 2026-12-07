import { useState } from 'react';
import { ReloadOutlined } from '@ant-design/icons';
import { Alert, Button, Card, Typography } from 'antd';
import { addTicketComment, updateTicketStatus } from '../api/tickets';
import { nextTicketAction, statusLabel } from '../constants/tickets';
import TicketDetailModal from '../features/tickets/TicketDetailModal';
import TicketFilterBar from '../features/tickets/TicketFilterBar';
import TicketStatusActionPanel from '../features/tickets/TicketStatusActionPanel';
import TicketTable from '../features/tickets/TicketTable';
import { useTicketDetail } from '../features/tickets/useTicketDetail';
import { useTicketList } from '../features/tickets/useTicketList';
import { getErrorMessage } from '../utils/errors';

const { Paragraph } = Typography;

/** Khu vực kỹ thuật viên: xem, trao đổi và cập nhật trạng thái các ticket được phân công. */
export default function TechnicianTickets() {
  const list = useTicketList({ clearOnLoad: true });
  const modal = useTicketDetail();

  const [actionBusy, setActionBusy] = useState(false);
  const [comment, setComment] = useState('');
  const [internal, setInternal] = useState(false);
  const [resolution, setResolution] = useState('');
  const [note, setNote] = useState('');

  async function openDetail(id: string) {
    setComment('');
    setInternal(false);
    setResolution('');
    setNote('');
    await modal.open(id);
  }

  async function submitStatus() {
    if (!modal.detail) return;
    const next = nextTicketAction(modal.detail.status);
    if (!next) return;
    if (next.needsResolution && !resolution.trim()) {
      modal.setError('Vui lòng nhập kết quả xử lý trước khi hoàn tất yêu cầu.');
      return;
    }
    setActionBusy(true);
    modal.setError('');
    try {
      const updated = await updateTicketStatus(modal.detail.id, {
        status: next.status,
        resolution: next.needsResolution ? resolution.trim() : null,
        note: note.trim() || null,
      });
      list.setNotice(`Đã chuyển ticket sang ${statusLabel(next.status)}.`);
      modal.setDetail(updated);
      setResolution('');
      setNote('');
      list.reload();
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không cập nhật được trạng thái ticket.'));
    } finally {
      setActionBusy(false);
    }
  }

  async function submitReopen() {
    if (!modal.detail) return;
    setActionBusy(true);
    modal.setError('');
    try {
      const updated = await updateTicketStatus(modal.detail.id, {
        status: 'InProgress',
        note: note.trim() || 'Kỹ thuật viên mở lại để xử lý bổ sung',
      });
      list.setNotice('Đã mở lại ticket sang Đang xử lý.');
      modal.setDetail(updated);
      setNote('');
      list.reload();
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không mở lại được ticket.'));
    } finally {
      setActionBusy(false);
    }
  }

  async function submitComment() {
    if (!modal.detail || !comment.trim()) return;
    setActionBusy(true);
    modal.setError('');
    try {
      await addTicketComment(modal.detail.id, { content: comment.trim(), isInternal: internal });
      setComment('');
      setInternal(false);
      await modal.refreshCurrent(modal.detail.id);
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không gửi được bình luận.'));
    } finally {
      setActionBusy(false);
    }
  }

  return (
    <Card title="Yêu cầu hỗ trợ được phân công" style={{ marginTop: 16 }}>
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          marginBottom: 16,
          flexWrap: 'wrap',
          gap: 8,
        }}
      >
        <Paragraph style={{ margin: 0 }}>
          Danh sách các yêu cầu hỗ trợ người dùng được quản trị viên phân công cho bạn xử lý.
        </Paragraph>
        <Button icon={<ReloadOutlined />} aria-label="Làm mới" onClick={list.reload}>
          Làm mới
        </Button>
      </div>

      {list.notice && (
        <Alert
          type="success"
          showIcon
          message={list.notice}
          closable
          onClose={() => list.setNotice('')}
          style={{ marginBottom: 16 }}
        />
      )}
      {list.error && (
        <Alert
          type="error"
          showIcon
          message={list.error}
          action={<Button onClick={list.reload}>Thử lại</Button>}
          style={{ marginBottom: 16 }}
        />
      )}

      <TicketFilterBar
        draft={list.draft}
        onDraftChange={list.setDraft}
        onSearch={list.search}
        onReset={list.reset}
      />

      <TicketTable
        rows={list.rows}
        loading={list.loading}
        page={list.page}
        pageSize={list.pageSize}
        total={list.total}
        onPageChange={list.setPage}
        onSelectTicket={id => void openDetail(id)}
        scrollX={880}
        showCreator
        creatorWidth={160}
        actionLabel="Xem & xử lý"
        actionWidth={100}
        actionPrimaryGhost
        emptyText="Chưa có yêu cầu hỗ trợ nào được phân công."
      />

      <TicketDetailModal
        mode="staff"
        detail={modal.detail}
        loading={modal.loading}
        error={modal.error}
        actionBusy={actionBusy}
        onClose={modal.close}
        comment={comment}
        onCommentChange={setComment}
        onSubmitComment={() => void submitComment()}
        internal={internal}
        onInternalChange={setInternal}
        actionSlot={
          modal.detail && (
            <TicketStatusActionPanel
              status={modal.detail.status}
              title="Xử lý ticket"
              resolution={resolution}
              onResolutionChange={setResolution}
              note={note}
              onNoteChange={setNote}
              busy={actionBusy}
              onSubmitStatus={() => void submitStatus()}
              onSubmitReopen={() => void submitReopen()}
            />
          )
        }
      />
    </Card>
  );
}
