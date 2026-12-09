import { TICKET_CATEGORIES, TICKET_PRIORITIES } from '../../constants/tickets';
import type { TicketCategory, TicketPriority, TicketStatus } from '../../types/ticket';
import { fail, ok, type DemoRequestContext } from '../http';
import { demoNow, demoUid, type DemoState, type DemoTicket } from '../state';

const FORWARD_TRANSITIONS: Partial<Record<TicketStatus, TicketStatus>> = {
  Open: 'InProgress',
  InProgress: 'Resolved',
  Resolved: 'Closed',
};

/** Xử lý toàn bộ nhóm endpoint `/tickets` trong chế độ demo (kèm `assetId` và `reopen`). */
export function handleTickets(state: DemoState, ctx: DemoRequestContext): Response | null {
  if (!ctx.path.startsWith('/tickets')) return null;
  const actor = ctx.actor!;

  const isVisible = (ticket: DemoTicket) =>
    actor.role === 'Admin' ||
    ticket.createdByUserId === actor.id ||
    (actor.role === 'Technician' && ticket.assignedToUserId === actor.id);

  const toListRow = (ticket: DemoTicket) => ({
    id: ticket.id,
    ticketNumber: ticket.ticketNumber,
    title: ticket.title,
    category: ticket.category,
    priority: ticket.priority,
    status: ticket.status,
    createdByName: ticket.createdByName,
    assignedToName: ticket.assignedToName,
    assetId: ticket.assetId,
    assetCode: ticket.assetCode,
    assetName: ticket.assetName,
    createdAt: ticket.createdAt,
    updatedAt: ticket.updatedAt,
  });

  const toDetailRow = (ticket: DemoTicket) => ({
    ...toListRow(ticket),
    description: ticket.description,
    createdByUserId: ticket.createdByUserId,
    assignedToUserId: ticket.assignedToUserId,
    assignedToName: ticket.assignedToName,
    resolvedAt: ticket.resolvedAt,
    resolution: ticket.resolution,
    comments: ticket.comments.filter(comment => actor.role !== 'Employee' || !comment.isInternal),
    history: ticket.history,
  });

  if (ctx.path === '/tickets' && ctx.method === 'GET') {
    const search = (ctx.url.searchParams.get('search') ?? '').toLocaleLowerCase('vi');
    const status = ctx.url.searchParams.get('status');
    const category = ctx.url.searchParams.get('category');
    const priority = ctx.url.searchParams.get('priority');
    const assetId = ctx.url.searchParams.get('assetId');

    const rows = state.tickets.filter(isVisible).filter(
      ticket =>
        (!search ||
          `${ticket.ticketNumber} ${ticket.title} ${ticket.createdByName}`
            .toLocaleLowerCase('vi')
            .includes(search)) &&
        (!status || ticket.status === status) &&
        (!category || ticket.category === category) &&
        (!priority || ticket.priority === priority) &&
        (!assetId || ticket.assetId === assetId),
    );

    const pageSize = Math.min(100, Math.max(1, Number(ctx.url.searchParams.get('pageSize')) || 20));
    const pageNumber = Math.max(1, Number(ctx.url.searchParams.get('page')) || 1);
    return ok({
      items: rows.slice((pageNumber - 1) * pageSize, pageNumber * pageSize).map(toListRow),
      totalCount: rows.length,
      page: pageNumber,
      pageSize,
      totalPages: Math.ceil(rows.length / pageSize),
      hasPreviousPage: pageNumber > 1,
      hasNextPage: pageNumber * pageSize < rows.length,
    });
  }

  if (ctx.path === '/tickets' && ctx.method === 'POST') {
    if (actor.role !== 'Employee') {
      return fail('Chỉ nhân viên được gửi yêu cầu hỗ trợ.', 403);
    }
    const title = String(ctx.body.title ?? '').trim();
    const description = String(ctx.body.description ?? '').trim();
    const category = ctx.body.category as TicketCategory;
    const priority = ctx.body.priority as TicketPriority;
    if (title.length < 5 || description.length < 10) {
      return fail('Tiêu đề tối thiểu 5 ký tự và mô tả tối thiểu 10 ký tự.');
    }
    if (!TICKET_CATEGORIES.includes(category) || !TICKET_PRIORITIES.includes(priority)) {
      return fail('Danh mục hoặc ưu tiên không hợp lệ.');
    }

    const requestedAssetId =
      typeof ctx.body.assetId === 'string' && ctx.body.assetId.trim()
        ? ctx.body.assetId.trim()
        : null;
    const linkedAsset = requestedAssetId
      ? state.assets.find(asset => asset.id === requestedAssetId)
      : undefined;
    if (requestedAssetId && !linkedAsset) {
      return fail('Thiết bị liên quan không tồn tại.', 400);
    }
    if (linkedAsset && ['Retired', 'Disabled'].includes(linkedAsset.status)) {
      return fail('Không thể gắn thiết bị đã ngừng sử dụng hoặc bị vô hiệu hóa vào yêu cầu hỗ trợ.', 400);
    }

    const ticket: DemoTicket = {
      id: demoUid(),
      ticketNumber: `TKT-${new Date().getFullYear()}-${String(++state.ticketSequence).padStart(4, '0')}`,
      title,
      description,
      category,
      priority,
      status: 'Open',
      createdByUserId: actor.id,
      createdByName: actor.fullName,
      assignedToUserId: null,
      assignedToName: null,
      assetId: linkedAsset?.id ?? null,
      assetCode: linkedAsset?.assetCode ?? null,
      assetName: linkedAsset?.name ?? null,
      createdAt: demoNow(),
      updatedAt: null,
      resolvedAt: null,
      resolution: null,
      comments: [],
      history: [],
    };
    state.tickets.push(ticket);
    return ok(toDetailRow(ticket));
  }

  const ticketMatch = ctx.path.match(/^\/tickets\/([^/]+)(?:\/(status|comments|assign|reopen))?$/);
  if (ticketMatch) {
    const [, rawId, action] = ticketMatch;
    const id = decodeURIComponent(rawId);
    const ticket = state.tickets.find(item => item.id === id);
    if (!ticket || !isVisible(ticket)) {
      return fail('Không tìm thấy yêu cầu hỗ trợ.', 404);
    }

    if (!action && ctx.method === 'GET') {
      return ok(toDetailRow(ticket));
    }

    if (action === 'comments' && ctx.method === 'POST') {
      if (ticket.status === 'Closed') {
        return fail('Yêu cầu hỗ trợ đã đóng; không thể bình luận thêm.', 400);
      }
      const content = String(ctx.body.content ?? '').trim();
      if (!content) {
        return fail('Nội dung bình luận không được để trống.');
      }
      if (ctx.body.isInternal && actor.role === 'Employee') {
        return fail('Nhân viên không được tạo ghi chú nội bộ.', 403);
      }
      const comment = {
        id: demoUid(),
        authorUsername: actor.username,
        content,
        isInternal: Boolean(ctx.body.isInternal) && actor.role !== 'Employee',
        createdAt: demoNow(),
      };
      ticket.comments.push(comment);
      ticket.updatedAt = demoNow();
      return ok(comment);
    }

    if (action === 'assign' && ctx.method === 'PATCH') {
      if (actor.role !== 'Admin') {
        return fail('Chỉ quản trị viên được phân công yêu cầu hỗ trợ.', 403);
      }
      if (ticket.status === 'Closed') {
        return fail('Yêu cầu hỗ trợ đã đóng; không thể thay đổi phân công.', 400);
      }
      const noteText = typeof ctx.body.note === 'string' && ctx.body.note ? ` Ghi chú: ${ctx.body.note}` : '';
      if (ctx.body.assignedToUserId) {
        const technician = state.users.find(
          user =>
            user.id === ctx.body.assignedToUserId &&
            user.role === 'Technician' &&
            user.status === 'Active',
        );
        if (!technician) {
          return fail('Kỹ thuật viên không tồn tại hoặc không ở trạng thái hoạt động.', 400);
        }
        ticket.assignedToUserId = technician.id;
        ticket.assignedToName = technician.fullName;
        ticket.history.push({
          fromStatus: ticket.status,
          toStatus: ticket.status,
          changedByUsername: actor.username,
          note: `Phân công cho ${technician.fullName} (${technician.username}).${noteText}`,
          changedAt: demoNow(),
        });
      } else {
        ticket.assignedToUserId = null;
        ticket.assignedToName = null;
        ticket.history.push({
          fromStatus: ticket.status,
          toStatus: ticket.status,
          changedByUsername: actor.username,
          note: `Hủy phân công.${noteText}`,
          changedAt: demoNow(),
        });
      }
      ticket.updatedAt = demoNow();
      return ok(toDetailRow(ticket));
    }

    if (action === 'reopen' && ctx.method === 'POST') {
      if (ticket.createdByUserId !== actor.id && actor.role !== 'Admin') {
        return fail('Chỉ người tạo yêu cầu mới được mở lại ticket.', 403);
      }
      if (ticket.status !== 'Resolved') {
        return fail('Chỉ ticket ở trạng thái Đã xử lý mới có thể mở lại.');
      }
      const reopenNote =
        String(ctx.body.note ?? '').trim() || 'Nhân viên báo sự cố chưa khắc phục dứt điểm.';
      const timestamp = demoNow();
      ticket.history.push({
        fromStatus: 'Resolved',
        toStatus: 'InProgress',
        changedByUsername: actor.username,
        note: reopenNote,
        changedAt: timestamp,
      });
      ticket.status = 'InProgress';
      ticket.updatedAt = timestamp;
      return ok(toDetailRow(ticket));
    }

    if (action === 'status' && ctx.method === 'PATCH') {
      const canUpdate =
        actor.role === 'Admin' ||
        (actor.role === 'Technician' && ticket.assignedToUserId === actor.id);
      if (!canUpdate) {
        return fail(
          'Chỉ quản trị viên hoặc kỹ thuật viên được giao mới được cập nhật trạng thái.',
          403,
        );
      }
      const targetStatus = ctx.body.status as TicketStatus;
      const isReopenTransition = ticket.status === 'Resolved' && targetStatus === 'InProgress';
      if (!isReopenTransition && FORWARD_TRANSITIONS[ticket.status] !== targetStatus) {
        return fail('Chuyển trạng thái không hợp lệ.');
      }
      const resolution = String(ctx.body.resolution ?? '').trim();
      if (targetStatus === 'Resolved' && !resolution) {
        return fail('Vui lòng nhập kết quả xử lý.');
      }
      const timestamp = demoNow();
      ticket.history.push({
        fromStatus: ticket.status,
        toStatus: targetStatus,
        changedByUsername: actor.username,
        note: ctx.body.note ? String(ctx.body.note).trim() || null : null,
        changedAt: timestamp,
      });
      ticket.status = targetStatus;
      ticket.updatedAt = timestamp;
      if (targetStatus === 'Resolved') {
        ticket.resolution = resolution;
        ticket.resolvedAt = timestamp;
      }
      return ok(toDetailRow(ticket));
    }
  }

  return fail('Thao tác ticket chưa được hỗ trợ trong demo.', 400);
}
