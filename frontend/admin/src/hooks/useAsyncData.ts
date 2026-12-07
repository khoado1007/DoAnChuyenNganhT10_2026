import { useCallback, useEffect, useRef, useState, type DependencyList, type Dispatch, type SetStateAction } from 'react';
import { getErrorMessage } from '../utils/errors';

/** Tùy chọn cấu hình cho hook tải dữ liệu bất đồng bộ `useAsyncData`. */
export interface UseAsyncDataOptions<T> {
  /** Giá trị khởi tạo trước khi có dữ liệu từ API. */
  initialData: T;
  /** Thông báo lỗi dự phòng khi ngoại lệ không có `message`. */
  fallbackError?: string;
  /** Có thực thi request hay không (mặc định `true`). */
  enabled?: boolean;
  /** Đặt lại `data` về `initialData` mỗi lần bắt đầu tải mới. */
  resetOnLoad?: boolean;
  /** Đặt lại `data` về `initialData` khi xảy ra lỗi. */
  resetOnError?: boolean;
}

/** Kết quả trả về của hook `useAsyncData`. */
export interface UseAsyncDataResult<T> {
  data: T;
  setData: Dispatch<SetStateAction<T>>;
  loading: boolean;
  error: string;
  setError: Dispatch<SetStateAction<string>>;
  reload: () => void;
}

/**
 * Hook dùng chung quản lý vòng đời `AbortController`, trạng thái `loading`, `error` và `reload`.
 * Tự động hủy request trước đó khi dependency thay đổi hoặc component bị tháo.
 */
export function useAsyncData<T>(
  fetcher: (signal: AbortSignal) => Promise<T>,
  deps: DependencyList,
  options: UseAsyncDataOptions<T>,
): UseAsyncDataResult<T> {
  const {
    initialData,
    fallbackError = 'Không thể tải dữ liệu.',
    enabled = true,
    resetOnLoad = false,
    resetOnError = false,
  } = options;

  const [data, setData] = useState<T>(initialData);
  const [loading, setLoading] = useState(enabled);
  const [error, setError] = useState('');
  const [revision, setRevision] = useState(0);

  // Giữ tham chiếu hàm fetcher mới nhất để tránh tạo vòng lặp effect không cần thiết.
  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;
  const initialDataRef = useRef(initialData);

  const reload = useCallback(() => {
    setRevision(value => value + 1);
  }, []);

  useEffect(() => {
    if (!enabled) {
      setLoading(false);
      return;
    }

    const controller = new AbortController();
    setLoading(true);
    setError('');
    if (resetOnLoad) {
      setData(initialDataRef.current);
    }

    fetcherRef
      .current(controller.signal)
      .then(result => {
        if (!controller.signal.aborted) {
          setData(result);
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) {
          if (resetOnError) {
            setData(initialDataRef.current);
          }
          setError(getErrorMessage(cause, fallbackError));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });

    return () => controller.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, enabled, revision, fallbackError, resetOnLoad, resetOnError]);

  return { data, setData, loading, error, setError, reload };
}
