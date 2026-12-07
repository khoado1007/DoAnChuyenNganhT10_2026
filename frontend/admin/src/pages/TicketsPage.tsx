import { useState } from 'react';
import { ReloadOutlined } from '@ant-design/icons';
import { Alert, Button } from 'antd';
import { addTicketComment, assignTicket, updateTicketStatus } from '../api/tickets';
import { nextTicketAction, statusLabel } from '../constants/tickets';
import TicketAssignPanel from '../features/tickets/TicketAssignPanel';
import TicketDetailModal from '../features/tickets/TicketDetailModal';
import TicketFilterBar from '../features/tickets/TicketFilterBar';
import TicketStatusActionPanel from '../features/tickets/TicketStatusActionPanel';
import TicketTable from '../features/tickets/TicketTable';
import { useTicketDetail } from '../features/tickets/useTicketDetail';
import { useTicketList } from '../features/tickets/useTicketList';
import { useAdminUsers } from '../hooks/useAdminUsers';
import { getErrorMessage } from '../utils/errors';

/** Trang quản trị yêu cầu hỗ trợ: lọc, phân công kỹ thuật viên, trao đổi và chuyển trạng thái ticket. */
export default function TicketsPage() {
  const { users: allUsers } = useAdminUsers();
  const technicians = allUsers.filter(user => user.role === 'Technician' && user.status === 'Active');

  const list = useTicketList({ clearOnLoad: true, forceReloadOnFilter: true });
  const modal = useTicketDetail();

  const [actionBusy, setActionBusy] = useState(false);
  const [comment, setComment] = useState('');
  const [internal, setInternal] = useState(false);
  const [resolution, setResolution] = useState('');
  const [note, setNote] = useState('');
  const [assigneeId, setAssigneeId] = useState<string | null>(null);
  const [assignNote, setAssignNote] = useState('');

  async function openDetail(id: string) {
    list.setNotice('');
    setComment('');
    setInternal(false);
    setResolution('');
    setNote('');
    setAssigneeId(null);
    setAssignNote('');
    const data = await modal.open(id);
    if (data) {
      setAssigneeId(data.assignedToUserId ?? null);
    }
  }

  async function submitAssign() {
    if (!modal.detail) return;
    setActionBusy(true);
    modal.setError('');
    list.setNotice('');
    try {
      const updated = await assignTicket(modal.detail.id, {
        assignedToUserId: assigneeId || null,
        note: assignNote.trim() || null,
      });
      modal.setDetail(updated);
      setAssignNote('');
      list.setNotice(
        assigneeId ? 'Đã cập nhật phân công xử lý ticket.' : 'Đã hủy phân công xử lý ticket.',
      );
      list.reload();
    } catch (cause) {
      modal.setError(getErrorMessage(cause, 'Không cập nhật được phân công ticket.'));
    } finally {
      setActionBusy(false);
    }
  }

  async function submitStatus() {
    if (!modal.detail) return;
    const next = nextTicketAction(modal.detail.status);
    if (!next) return;
    if (next.needsResolution && !resolution.trim()) {
      modal.setError('Vui lòng nhập kết quả xử lý trước khi hoàn tất ticket.');
      return;
    }
    setActionBusy(true);
    modal.setError('');
    list.setNotice('');
    try {
      const updated = await updateTicketStatus(modal.detail.id, {
        status: next.status,
        resolution: next.needsResolution ? resolution.trim() : null,
        note: note.trim() || null,
      });
      modal.setDetail(updated);
      setResolution('');
      setNote('');
      list.setNotice(`Đã chuyển ${updated.ticketNumber} sang ${statusLabel(updated.status).toLowerCase()}.`);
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
    list.setNotice('');
    try {
      const updated = await updateTicketStatus(modal.detail.id, {
        status: 'InProgress',
        note: note.trim() || 'Mở lại ticket để kiểm tra bổ sung',
      });
      modal.setDetail(updated);
      setNote('');
      list.setNotice(`Đã mở lại ${updated.ticketNumber} sang trạng thái đang xử lý.`);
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
    <main className="page-content">
      <div className="page-heading">
        <div>
          <span className="eyebrow">DỊCH VỤ CNTT</span>
          <h1>Yêu cầu hỗ trợ</h1>
          <p className="page-description">
            Nhân viên gửi yêu cầu; quản trị viên tiếp nhận, cập nhật xử lý và đóng ticket.
          </p>
        </div>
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
        showSearchIcon
      />

      <TicketTable
        rows={list.rows}
        loading={list.loading}
        page={list.page}
        pageSize={list.pageSize}
        total={list.total}
        onPageChange={list.setPage}
        onSelectTicket={id => void openDetail(id)}
        scrollX={1050}
        showCreator
        showAssignee
        showTotal
        emptyText="Chưa có yêu cầu hỗ trợ phù hợp."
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
        assignSlot={
          modal.detail && (
            <TicketAssignPanel
              technicians={technicians}
              currentAssigneeId={modal.detail.assignedToUserId ?? null}
              assigneeId={assigneeId}
              onAssigneeChange={setAssigneeId}
              note={assignNote}
              onNoteChange={setAssignNote}
              busy={actionBusy}
              onSubmit={() => void submitAssign()}
            />
          )
        }
        actionSlot={
          modal.detail && (
            <TicketStatusActionPanel
              status={modal.detail.status}
              title="Xử lý"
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
    </main>
  );
}
