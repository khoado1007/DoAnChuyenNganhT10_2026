import { DownloadOutlined } from '@ant-design/icons';
import { Button, Card, Input } from 'antd';
import type { ProfileFile } from '../types/machine';

/** Props tối thiểu cho trình xem/sửa file đang mở trên Desktop mô phỏng (SRP + ISP). */
export interface DesktopFilePreviewProps {
  selected: Pick<ProfileFile, 'name'> | null;
  text: string | null;
  pdf: string | null;
  busy: boolean;
  onTextChange: (value: string) => void;
  onSaveText: () => void;
}

/** Hiển thị trình soạn thảo TXT/CSV hoặc khung xem trước PDF cho file đang chọn. */
export default function DesktopFilePreview({
  selected,
  text,
  pdf,
  busy,
  onTextChange,
  onSaveText,
}: DesktopFilePreviewProps) {
  return (
    <>
      {text !== null && selected && (
        <Card title={`Chỉnh sửa · ${selected.name}`} style={{ marginTop: 16 }}>
          <Input.TextArea
            aria-label="Nội dung TXT/CSV"
            rows={12}
            value={text}
            onChange={event => onTextChange(event.target.value)}
            disabled={busy}
          />
          <div style={{ marginTop: 12, display: 'flex', justifyContent: 'flex-end' }}>
            <Button type="primary" loading={busy} onClick={onSaveText}>
              Lưu nội dung
            </Button>
          </div>
        </Card>
      )}

      {pdf && (
        <Card
          title={selected?.name ?? 'Tài liệu PDF'}
          style={{ marginTop: 16 }}
          extra={
            <Button
              type="primary"
              icon={<DownloadOutlined />}
              href={pdf}
              download={selected?.name}
            >
              Tải PDF
            </Button>
          }
        >
          <iframe
            title="Xem PDF"
            src={pdf}
            style={{ width: '100%', height: 600, border: '1px solid #E2E8F0', borderRadius: 8 }}
          />
        </Card>
      )}
    </>
  );
}
