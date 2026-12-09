import { useCallback, useState } from 'react';
import { App as AntApp } from 'antd';
import type { PagedResult } from '../types/api';
import { buildDatedCsvFilename, downloadCsvFile, type CsvColumn } from '../utils/csvExport';
import { getErrorMessage } from '../utils/errors';
import { fetchFilteredPages } from '../utils/pagination';

/** Cấu hình một lượt xuất CSV từ endpoint phân trang hiện tại. */
export interface CsvExportOptions<T> {
  filenamePrefix: string;
  columns: readonly CsvColumn<T>[];
  fetchPage: (page: number, pageSize: number) => Promise<PagedResult<T>>;
  maxRows?: number;
  pageSize?: number;
  emptyMessage?: string;
}

/**
 * Hook quản lý trạng thái tải, gọi phân trang an toàn tối đa 1.000 dòng,
 * xuất tệp CSV chuẩn UTF-8 BOM cho Excel và hiển thị thông báo tiếng Việt (SRP + DIP).
 */
export function useCsvExport() {
  const { message } = AntApp.useApp();
  const [exporting, setExporting] = useState(false);

  const exportCsv = useCallback(async <T,>(options: CsvExportOptions<T>) => {
    setExporting(true);
    try {
      const maxRows = options.maxRows ?? 1000;
      const result = await fetchFilteredPages(options.fetchPage, {
        pageSize: options.pageSize ?? 100,
        maxRows,
      });

      if (result.items.length === 0) {
        message.info(options.emptyMessage ?? 'Không có dữ liệu phù hợp bộ lọc để xuất.');
        return;
      }

      const filename = buildDatedCsvFilename(options.filenamePrefix);
      downloadCsvFile(filename, options.columns, result.items);

      if (result.truncated) {
        message.success(
          `Đã xuất ${result.items.length}/${result.totalCount} dòng đầu tiên (giới hạn tối đa ${maxRows} dòng/lần).`,
        );
      } else {
        message.success(`Đã xuất ${result.items.length} dòng ra tệp ${filename}.`);
      }
    } catch (cause) {
      message.error(getErrorMessage(cause, 'Không xuất được tệp CSV. Vui lòng thử lại.'));
    } finally {
      setExporting(false);
    }
  }, [message]);

  return { exporting, exportCsv };
}
