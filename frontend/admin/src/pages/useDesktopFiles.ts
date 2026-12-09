import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { executeProfileOperation } from '../api/machines';
import type {
  FileDialogAction,
  FileOperation,
  MachineProfile,
  ProfileFile,
  ProfileFolder,
  WritableProfileFolder,
} from '../types/machine';
import { getErrorMessage } from '../utils/errors';
import {
  EDITABLE_TEXT_EXT_REGEX,
  encodeBytes,
  isAllowedUploadFile,
  MAX_UPLOAD_FILE_BYTES,
  openProfileFileContent,
} from '../utils/files';
import { createUuid } from '../utils/uuid';

/** Giao diện tường minh của bộ điều khiển File Manager dùng trong `DesktopFiles` (ISP). */
export interface DesktopFilesController {
  profile: MachineProfile;
  folder: ProfileFolder;
  selected: ProfileFile | null;
  text: string | null;
  setText: (value: string | null) => void;
  pdf: string;
  deleted: string | null;
  error: string;
  busy: boolean;
  action: FileDialogAction | null;
  name: string;
  setName: (value: string) => void;
  target: WritableProfileFolder;
  setTarget: (value: WritableProfileFolder) => void;
  run: (input: FileOperation | (() => Promise<FileOperation>)) => Promise<void>;
  select: (file: ProfileFile | null) => void;
  changeFolder: (value: ProfileFolder) => void;
  importFile: (file: File) => Promise<void> | undefined;
  openDialog: (kind: FileDialogAction) => void;
  closeDialog: () => void;
  submitDialog: () => Promise<void> | undefined;
  saveText: () => Promise<void> | undefined;
}

/**
 * Hook quản lý thao tác file trên Desktop/Documents/RecycleBin của một phiên máy.
 * Đảm bảo khóa đồng thời (`inFlight`) và tái sử dụng `requestId` khi gặp lỗi mạng/timeout
 * không xác định kết quả để thử lại an toàn (idempotency).
 */
export function useDesktopFiles(
  initialProfile: MachineProfile,
  onSessionExpired: (message: string) => void,
): DesktopFilesController {
  const [profile, setProfile] = useState(initialProfile);
  const [folder, setFolder] = useState<ProfileFolder>('Desktop');
  const [selected, setSelected] = useState<ProfileFile | null>(null);
  const [text, setText] = useState<string | null>(null);
  const [pdf, setPdf] = useState('');
  const [deleted, setDeleted] = useState<string | null>(null);
  const [action, setAction] = useState<FileDialogAction | null>(null);
  const [name, setName] = useState('');
  const [target, setTarget] = useState<WritableProfileFolder>('Documents');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  // Chỉ cho phép một thao tác file chạy tại một thời điểm để tránh lệch quota và snapshot.
  const inFlight = useRef(false);
  // Lưu `requestId` theo khóa JSON của thao tác để tái sử dụng khi thử lại sau lỗi mạng không rõ kết quả.
  const retryIds = useRef(new Map<string, string>());
  const lifetime = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    lifetime.current = controller;
    return () => controller.abort();
  }, []);

  // Giải phóng Object URL của bản xem trước PDF cũ khi đóng hoặc đổi file.
  useEffect(
    () => () => {
      if (pdf) URL.revokeObjectURL(pdf);
    },
    [pdf],
  );

  function select(file: ProfileFile | null) {
    setSelected(file);
    setText(null);
    setPdf('');
  }

  function changeFolder(value: ProfileFolder) {
    setFolder(value);
    select(null);
  }

  function presentContent(base64: string, filename: string) {
    const opened = openProfileFileContent(base64, filename);
    if (opened.kind === 'text') {
      setText(opened.content);
    } else if (opened.kind === 'pdf') {
      setPdf(opened.objectUrl);
    }
  }

  async function run(input: FileOperation | (() => Promise<FileOperation>)) {
    const signal = lifetime.current?.signal;
    if (!signal || signal.aborted || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setError('');
    let key: string | undefined;
    try {
      const operation = typeof input === 'function' ? await input() : input;
      if (signal.aborted) return;
      key = JSON.stringify(operation);
      const requestId = retryIds.current.get(key) ?? createUuid();
      retryIds.current.set(key, requestId);

      const snapshot = await executeProfileOperation(
        initialProfile.deviceId,
        initialProfile.sessionId,
        { ...operation, requestId },
        signal,
      );
      if (signal.aborted) return;

      retryIds.current.delete(key);
      setProfile(snapshot);
      setAction(null);
      if (operation.kind === 'delete') setDeleted(operation.fileId);
      if (operation.kind === 'restore' || (operation.kind === 'purge' && deleted === operation.fileId)) {
        setDeleted(null);
      }

      if (operation.kind === 'read' && snapshot.contentBase64 != null) {
        presentContent(snapshot.contentBase64, selected?.name ?? 'document');
      } else if (operation.kind !== 'list') {
        select(null);
      }
    } catch (cause) {
      if (signal.aborted) return;
      // Chỉ giữ lại `requestId` khi kết quả ở server chưa chắc chắn (rớt mạng, 0, 408, 429, 502/503/504).
      const uncertain =
        cause instanceof TypeError ||
        (cause instanceof ApiError && [0, 408, 429, 502, 503, 504].includes(cause.status));
      if (key && !uncertain) {
        retryIds.current.delete(key);
      }
      const message = getErrorMessage(cause, 'Thao tác file không thành công.');
      if (cause instanceof ApiError && [401, 403, 423].includes(cause.status)) {
        onSessionExpired(message);
      } else {
        setError(message);
      }
    } finally {
      inFlight.current = false;
      if (!signal.aborted) {
        setBusy(false);
      }
    }
  }

  function importFile(file: File) {
    if (folder === 'RecycleBin') return;
    if (!isAllowedUploadFile(file.name) || file.size > MAX_UPLOAD_FILE_BYTES) {
      setError('Chỉ nhận tài liệu Office, PDF, TXT, CSV, desktop.ini tối đa 8 MiB.');
      return;
    }
    const targetFolder: WritableProfileFolder = folder;
    return run(async () => ({
      kind: 'create',
      folder: targetFolder,
      name: file.name,
      contentBase64: encodeBytes(new Uint8Array(await file.arrayBuffer())),
    }));
  }

  function openDialog(kind: FileDialogAction) {
    setName(kind === 'create' ? 'document.txt' : selected?.name ?? '');
    setAction(kind);
  }

  function submitDialog() {
    if (action === 'create') {
      if (folder === 'RecycleBin') return;
      if (!EDITABLE_TEXT_EXT_REGEX.test(name)) {
        setError('Tạo tài liệu mới chỉ hỗ trợ TXT/CSV.');
        return;
      }
      return run({ kind: 'create', folder, name, contentBase64: '' });
    }
    if (!selected || !action) return;
    const { fileId } = selected;
    if (action === 'rename') return run({ kind: 'rename', fileId, newName: name });
    if (action === 'move') return run({ kind: 'move', fileId, targetFolder: target });
    return run({ kind: 'copy', fileId, newName: name, targetFolder: target });
  }

  function saveText() {
    if (selected && text !== null) {
      return run({
        kind: 'write',
        fileId: selected.fileId,
        contentBase64: encodeBytes(new TextEncoder().encode(text)),
      });
    }
  }

  return {
    profile,
    folder,
    selected,
    text,
    setText,
    pdf,
    deleted,
    error,
    busy,
    run,
    select,
    changeFolder,
    importFile,
    action,
    openDialog,
    closeDialog: () => setAction(null),
    name,
    setName,
    target,
    setTarget,
    submitDialog,
    saveText,
  };
}
