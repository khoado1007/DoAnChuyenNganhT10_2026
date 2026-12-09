import type { ReactNode } from 'react';
import {
  DeleteOutlined,
  DesktopOutlined,
  FileAddOutlined,
  FileTextOutlined,
  FolderOpenOutlined,
  LogoutOutlined,
  ReloadOutlined,
  RollbackOutlined,
  UploadOutlined,
} from '@ant-design/icons';
import { Button, Input, Modal, Popconfirm, Select, Space, Table, Tag } from 'antd';
import {
  FILE_DIALOG_ACTION_LABELS,
  FOLDER_LABELS,
  FOLDER_OPTIONS,
  WRITABLE_FOLDER_OPTIONS,
} from '../constants/files';
import type { ProfileFile, ProfileFolder } from '../types/machine';
import { ALLOWED_UPLOAD_ACCEPT } from '../utils/files';
import { formatBytes } from '../utils/format';
import { modalCloseGuard } from '../utils/form';
import DesktopFilePreview from './DesktopFilePreview';
import ProfileQuotaStrip from './ProfileQuotaStrip';
import type { DesktopFilesController } from './useDesktopFiles';

/** Props cho trình quản lý file mô phỏng trên desktop. */
export interface DesktopFilesProps {
  files: DesktopFilesController;
  leaving: boolean;
  onLeave: () => void;
}

const FOLDER_ICONS: Record<ProfileFolder, ReactNode> = {
  Desktop: <DesktopOutlined />,
  Documents: <FolderOpenOutlined />,
  RecycleBin: <DeleteOutlined />,
};

/** Hiển thị File Manager mô phỏng (Desktop, Documents, Thùng rác), ủy quyền dải quota và trình xem/sửa file theo SRP. */
export default function DesktopFiles({ files, leaving, onLeave }: DesktopFilesProps) {
  const { profile, folder, selected, deleted, action, run } = files;
  const { quota } = profile;
  const busy = files.busy || leaving;
  const full = !quota.exempt && !quota.remainingFiles;

  return (
    <>
      <div className="workstation-desktop">
        <aside className="desktop-shortcuts" aria-label="Thư mục máy trạm">
          <div className="desktop-shortcuts-label">Thư mục</div>
          {FOLDER_OPTIONS.map(({ value, label }) => {
            const count = profile.files.filter(file => file.folder === value).length;
            return (
              <button
                key={value}
                className={`${folder === value ? 'active' : ''}${value === 'RecycleBin' ? ' is-trash' : ''}`}
                disabled={busy}
                onClick={() => files.changeFolder(value)}
              >
                {FOLDER_ICONS[value]}
                <span>{label}</span>
                <span className="desktop-folder-count">{count}</span>
              </button>
            );
          })}
        </aside>

        <section className="file-manager">
          <div className="file-manager-title">
            <FolderOpenOutlined aria-hidden="true" />
            <span>File Manager</span>
            <span>{FOLDER_LABELS[folder]}</span>
          </div>

          <div className="file-manager-body">
            <ProfileQuotaStrip profile={profile} full={full} />

            <div className="file-toolbar">
              <Space wrap>
                {folder !== 'RecycleBin' && (
                  <>
                    <Button
                      type="primary"
                      icon={<FileAddOutlined />}
                      disabled={busy || full}
                      onClick={() => files.openDialog('create')}
                    >
                      Tạo TXT/CSV
                    </Button>
                    <label className="file-import">
                      <UploadOutlined /> Nhập tài liệu
                      <input
                        type="file"
                        aria-label="Nhập tài liệu"
                        disabled={busy || full}
                        accept={ALLOWED_UPLOAD_ACCEPT}
                        onChange={event => {
                          const file = event.target.files?.[0];
                          event.target.value = '';
                          if (file) void files.importFile(file);
                        }}
                      />
                    </label>
                  </>
                )}
                <Button
                  icon={<ReloadOutlined />}
                  disabled={busy}
                  onClick={() => void run({ kind: 'list', folder })}
                >
                  Làm mới
                </Button>
              </Space>

              {deleted && (
                <Button
                  icon={<RollbackOutlined />}
                  disabled={busy || full}
                  onClick={() =>
                    void run({ kind: 'restore', fileId: deleted, targetFolder: 'Documents' })
                  }
                >
                  Khôi phục file vừa xóa
                </Button>
              )}
            </div>

            <Table<ProfileFile>
              scroll={{ x: 480 }}
              rowKey="fileId"
              size="middle"
              loading={busy}
              pagination={false}
              dataSource={profile.files.filter(file => file.folder === folder)}
              rowSelection={{
                type: 'radio',
                getCheckboxProps: () => ({ disabled: busy }),
                selectedRowKeys: selected ? [selected.fileId] : [],
                onChange: (_, rows) => files.select(rows[0] ?? null),
              }}
              columns={[
                {
                  title: 'Tên file',
                  dataIndex: 'name',
                  render: (value: string) => (
                    <span>
                      <FileTextOutlined style={{ color: '#0047AB', marginRight: 8 }} />
                      {value}
                    </span>
                  ),
                },
                {
                  title: 'Kích thước',
                  dataIndex: 'sizeBytes',
                  width: 130,
                  align: 'right',
                  render: (value: number) => <span className="tabular-nums">{formatBytes(value)}</span>,
                },
                {
                  title: 'Loại',
                  dataIndex: 'extension',
                  width: 100,
                  render: (value: string) => <Tag>{value}</Tag>,
                },
              ]}
              locale={{
                emptyText:
                  folder === 'RecycleBin'
                    ? 'Thùng rác đang trống.'
                    : 'Thư mục trống. Chọn "Tạo TXT/CSV" hoặc "Nhập tài liệu" để bắt đầu.',
              }}
            />

            {selected && (
              <div className="file-actions-bar">
                <span className="file-actions-selected">
                  Đang chọn: <strong>{selected.name}</strong>
                </span>
                <Space wrap>
                  {folder === 'RecycleBin' ? (
                    <>
                      <Button
                        type="primary"
                        disabled={busy || full}
                        onClick={() =>
                          void run({
                            kind: 'restore',
                            fileId: selected.fileId,
                            targetFolder: 'Documents',
                          })
                        }
                      >
                        Khôi phục vào Documents
                      </Button>
                      <Popconfirm
                        title="Xóa vĩnh viễn file này?"
                        description="Dữ liệu file sẽ bị xóa khỏi hệ thống và không thể khôi phục."
                        okText="Xóa vĩnh viễn"
                        okButtonProps={{ danger: true }}
                        cancelText="Hủy"
                        onConfirm={() => run({ kind: 'purge', fileId: selected.fileId })}
                      >
                        <Button danger disabled={busy}>
                          Xóa vĩnh viễn
                        </Button>
                      </Popconfirm>
                    </>
                  ) : (
                    <>
                      <Button
                        type="primary"
                        disabled={busy}
                        onClick={() => void run({ kind: 'read', fileId: selected.fileId })}
                      >
                        Mở / tải xuống
                      </Button>
                      {(['rename', 'move', 'copy'] as const).map(kind => (
                        <Button
                          key={kind}
                          disabled={busy || (kind === 'copy' && full)}
                          onClick={() => files.openDialog(kind)}
                        >
                          {FILE_DIALOG_ACTION_LABELS[kind]}
                        </Button>
                      ))}
                      <Popconfirm
                        title="Chuyển file vào thùng rác?"
                        description="File sẽ được chuyển vào Thùng rác và hoàn lại quota."
                        okText="Chuyển vào thùng rác"
                        cancelText="Hủy"
                        onConfirm={() => run({ kind: 'delete', fileId: selected.fileId })}
                      >
                        <Button danger disabled={busy}>
                          Xóa
                        </Button>
                      </Popconfirm>
                    </>
                  )}
                </Space>
              </div>
            )}

            <DesktopFilePreview
              selected={selected}
              text={files.text}
              pdf={files.pdf}
              busy={busy}
              onTextChange={files.setText}
              onSaveText={() => void files.saveText()}
            />
          </div>
        </section>
      </div>

      <footer className="workstation-taskbar">
        <span>
          <FolderOpenOutlined aria-hidden="true" /> File Manager · {FOLDER_LABELS[folder]}
        </span>
        <span className="workstation-taskbar-session">
          {profile.deviceName} · {profile.domainId}
        </span>
        <Button size="small" icon={<LogoutOutlined />} disabled={busy} onClick={onLeave}>
          Đăng xuất
        </Button>
      </footer>

      <Modal
        className="form-modal"
        title={action ? FILE_DIALOG_ACTION_LABELS[action] : undefined}
        open={Boolean(action)}
        confirmLoading={busy}
        closable={!busy}
        maskClosable={!busy}
        keyboard={!busy}
        okText="Xác nhận"
        cancelText="Hủy"
        onCancel={modalCloseGuard(busy, files.closeDialog)}
        onOk={() => void files.submitDialog()}
      >
        {action !== 'move' && (
          <Input
            aria-label="Tên file"
            placeholder="Ví dụ: bao-cao.txt"
            value={files.name}
            onChange={event => files.setName(event.target.value)}
            style={action === 'copy' ? { marginBottom: 12 } : undefined}
          />
        )}
        {(action === 'move' || action === 'copy') && (
          <Select
            aria-label="Thư mục đích"
            style={{ width: '100%' }}
            value={files.target}
            onChange={files.setTarget}
            options={WRITABLE_FOLDER_OPTIONS}
          />
        )}
      </Modal>
    </>
  );
}
