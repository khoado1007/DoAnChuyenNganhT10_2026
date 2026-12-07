import { useCallback, useEffect, useRef, useState } from 'react';
import { getTicketDetail } from '../../api/tickets';
import type { TicketDetail } from '../../types/ticket';
import { getErrorMessage } from '../../utils/errors';

/**
 * Hook quản lý tải và đóng chi tiết một ticket.
 * Kết hợp `AbortController` và bộ đếm tuần tự (`sequenceRef`) để ngăn race condition
 * khi người dùng chuyển nhanh giữa nhiều ticket hoặc đóng modal khi request chưa xong.
 */
export function useTicketDetail() {
  const [detail, setDetail] = useState<TicketDetail | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const controllerRef = useRef<AbortController | null>(null);
  const sequenceRef = useRef(0);

  useEffect(() => () => {
    controllerRef.current?.abort();
  }, []);

  const open = useCallback(async (id: string): Promise<TicketDetail | null> => {
    controllerRef.current?.abort();
    const controller = new AbortController();
    controllerRef.current = controller;
    const seq = ++sequenceRef.current;

    setLoading(true);
    setDetail(null);
    setError('');
    try {
      const data = await getTicketDetail(id, controller.signal);
      if (controller.signal.aborted || sequenceRef.current !== seq) {
        return null;
      }
      setDetail(data);
      return data;
    } catch (cause) {
      if (!controller.signal.aborted && sequenceRef.current === seq) {
        setError(getErrorMessage(cause, 'Không tải được chi tiết yêu cầu hỗ trợ.'));
      }
      return null;
    } finally {
      if (!controller.signal.aborted && sequenceRef.current === seq) {
        setLoading(false);
      }
    }
  }, []);

  const refreshCurrent = useCallback(async (id: string): Promise<TicketDetail | null> => {
    const seq = sequenceRef.current;
    const data = await getTicketDetail(id);
    if (sequenceRef.current !== seq) {
      return null;
    }
    setDetail(data);
    return data;
  }, []);

  const close = useCallback(() => {
    controllerRef.current?.abort();
    controllerRef.current = null;
    sequenceRef.current += 1;
    setLoading(false);
    setDetail(null);
    setError('');
  }, []);

  return {
    detail,
    setDetail,
    loading,
    error,
    setError,
    open,
    refreshCurrent,
    close,
  };
}
