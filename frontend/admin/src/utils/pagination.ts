import type { PagedResult } from '../types/api';

/** Tùy chọn tải nhiều trang phục vụ xuất dữ liệu có giới hạn trần an toàn. */
export interface FetchFilteredPagesOptions {
  /** Số bản ghi mỗi lượt gọi (mặc định 100, nằm gọn trong giới hạn clamp của backend). */
  pageSize?: number;
  /** Giới hạn trần tổng số dòng tải tối đa mỗi lần xuất (mặc định 1.000). */
  maxRows?: number;
}

/** Kết quả gom nhiều trang dữ liệu theo bộ lọc hiện tại. */
export interface FilteredPagesResult<T> {
  items: T[];
  totalCount: number;
  truncated: boolean;
}

/**
 * Tải tuần tự các trang từ một endpoint phân trang cho tới hết hoặc chạm ngưỡng `maxRows` (SRP).
 * Giúp xuất đủ dữ liệu khớp bộ lọc mà không cần nới lỏng giới hạn `pageSize` ở backend.
 */
export async function fetchFilteredPages<T>(
  fetchPage: (page: number, pageSize: number) => Promise<PagedResult<T>>,
  options: FetchFilteredPagesOptions = {},
): Promise<FilteredPagesResult<T>> {
  const pageSize = Math.max(1, options.pageSize ?? 100);
  const maxRows = Math.max(1, options.maxRows ?? 1000);

  const collected: T[] = [];
  let page = 1;
  let totalCount = 0;

  while (collected.length < maxRows) {
    const batchSize = Math.min(pageSize, maxRows - collected.length);
    const result = await fetchPage(page, batchSize);
    totalCount = result.totalCount;

    if (result.items.length === 0) {
      break;
    }

    collected.push(...result.items);

    const reachedEnd =
      result.hasNextPage === false ||
      collected.length >= totalCount ||
      result.items.length < batchSize;

    if (reachedEnd) {
      break;
    }

    page += 1;
  }

  const trimmed = collected.slice(0, maxRows);
  return {
    items: trimmed,
    totalCount,
    truncated: totalCount > trimmed.length,
  };
}
