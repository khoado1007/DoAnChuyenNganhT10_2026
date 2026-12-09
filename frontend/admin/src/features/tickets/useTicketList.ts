import { useCallback, useEffect, useState } from 'react';
import { listTickets } from '../../api/tickets';
import { EMPTY_TICKET_FILTERS, TICKET_PAGE_SIZE } from '../../constants/tickets';
import type { TicketFilters, TicketListItem } from '../../types/ticket';
import { getErrorMessage } from '../../utils/errors';

/** Tùy chọn cấu hình cho hook tải danh sách ticket phân trang. */
export interface UseTicketListOptions {
  /** Số dòng mỗi trang (mặc định 20). */
  pageSize?: number;
  /** Có xóa danh sách cũ ngay khi bắt đầu tải trang mới hay không. */
  clearOnLoad?: boolean;
  /** Có ép tải lại khi người dùng bấm Lọc / Đặt lại dù bộ lọc không đổi hay không. */
  forceReloadOnFilter?: boolean;
}

/**
 * Hook quản lý danh sách ticket có phân trang, bộ lọc nháp/đã áp dụng, thông báo và `AbortController`.
 */
export function useTicketList(options: UseTicketListOptions = {}) {
  const {
    pageSize = TICKET_PAGE_SIZE,
    clearOnLoad = false,
    forceReloadOnFilter = false,
  } = options;

  const [rows, setRows] = useState<TicketListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [revision, setRevision] = useState(0);
  const [draft, setDraft] = useState<TicketFilters>(EMPTY_TICKET_FILTERS);
  const [applied, setApplied] = useState<TicketFilters>(EMPTY_TICKET_FILTERS);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    if (clearOnLoad) {
      setRows([]);
    }
    setError('');

    listTickets(
      {
        page,
        pageSize,
        search: applied.search || undefined,
        status: applied.status || undefined,
        category: applied.category || undefined,
        priority: applied.priority || undefined,
      },
      controller.signal,
    )
      .then(data => {
        if (!controller.signal.aborted) {
          setRows(data.items);
          setTotal(data.totalCount);
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(cause, 'Không tải được danh sách yêu cầu hỗ trợ.'));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });

    return () => controller.abort();
  }, [page, pageSize, applied, revision, clearOnLoad]);

  const reload = useCallback(() => {
    setRevision(value => value + 1);
  }, []);

  const search = useCallback(() => {
    setApplied({ ...draft });
    setPage(1);
    if (forceReloadOnFilter) {
      setRevision(value => value + 1);
    }
  }, [draft, forceReloadOnFilter]);

  const reset = useCallback(() => {
    setDraft(EMPTY_TICKET_FILTERS);
    setApplied(EMPTY_TICKET_FILTERS);
    setPage(1);
    if (forceReloadOnFilter) {
      setRevision(value => value + 1);
    }
  }, [forceReloadOnFilter]);

  return {
    rows,
    total,
    page,
    pageSize,
    setPage,
    loading,
    error,
    notice,
    setNotice,
    draft,
    setDraft,
    applied,
    search,
    reset,
    reload,
  };
}
