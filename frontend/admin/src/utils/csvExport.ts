/** Định nghĩa một cột dữ liệu khi xuất CSV (OCP: mở rộng cột bằng cấu hình thuần). */
export interface CsvColumn<T> {
  header: string;
  value: (row: T) => string | number | boolean | null | undefined;
}

const FORMULA_PREFIX = /^[\s]*[=+\-@\t\r]/;

/**
 * Trung hòa các ô bắt đầu bằng ký tự công thức Excel (`=`, `+`, `-`, `@`, tab, CR)
 * để ngăn tấn công CSV Formula Injection khi mở bằng bảng tính.
 */
export function neutralizeCsvCell(raw: string): string {
  return FORMULA_PREFIX.test(raw) ? `'${raw}` : raw;
}

/** Thoát dấu ngoặc kép theo chuẩn RFC 4180 và bọc ngoặc kép khi ô chứa dấu phẩy, xuống dòng hoặc ngoặc kép. */
function escapeCsvCell(value: string | number | boolean | null | undefined): string {
  if (value === null || value === undefined) {
    return '';
  }

  const safe = neutralizeCsvCell(String(value));
  if (/[",\r\n]/.test(safe)) {
    return `"${safe.replace(/"/g, '""')}"`;
  }

  return safe;
}

/** Tạo chuỗi CSV chuẩn UTF-8 kèm BOM (`\uFEFF`) để mở trực tiếp trên Microsoft Excel không lỗi tiếng Việt. */
export function buildCsvContent<T>(columns: readonly CsvColumn<T>[], rows: readonly T[]): string {
  const headerLine = columns.map(column => escapeCsvCell(column.header)).join(',');
  const dataLines = rows.map(row =>
    columns.map(column => escapeCsvCell(column.value(row))).join(','),
  );
  return `\uFEFF${[headerLine, ...dataLines].join('\r\n')}`;
}

/** Sinh tên tệp CSV theo ngày cục bộ: `<prefix>-YYYY-MM-DD.csv`. */
export function buildDatedCsvFilename(prefix: string, now: Date = new Date()): string {
  const yyyy = now.getFullYear();
  const mm = String(now.getMonth() + 1).padStart(2, '0');
  const dd = String(now.getDate()).padStart(2, '0');
  return `${prefix}-${yyyy}-${mm}-${dd}.csv`;
}

/** Kích hoạt tải xuống tệp `.csv` chuẩn UTF-8 BOM ngay trên trình duyệt. */
export function downloadCsvFile<T>(
  filename: string,
  columns: readonly CsvColumn<T>[],
  rows: readonly T[],
): void {
  const csv = buildCsvContent(columns, rows);
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  try {
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    link.style.display = 'none';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  } finally {
    URL.revokeObjectURL(url);
  }
}
