import type { UserResponse } from '../../types/auth';
import {
  EDITABLE_TEXT_EXT_REGEX,
  isAllowedUploadFile,
  MAX_UPLOAD_FILE_BYTES,
} from '../../utils/files';
import { fail, ok } from '../http';
import {
  DEMO_FILE_AUDIT_ACTION,
  demoNow,
  demoUid,
  type DemoProfile,
  type DemoSession,
  type DemoState,
} from '../state';

const INVALID_FILENAME_CHARS_REGEX = /[\\/:*?"<>|\u0000-\u001f]/;

function isValidDemoFileName(name: string): boolean {
  return (
    name.length > 0 &&
    name.length <= 180 &&
    !INVALID_FILENAME_CHARS_REGEX.test(name) &&
    name !== '..' &&
    !/[. ]$/.test(name) &&
    isAllowedUploadFile(name)
  );
}

/**
 * Xử lý endpoint `POST /machines/:deviceId/files/operations` trong bộ nhớ demo,
 * bao gồm chống lặp `requestId`, kiểm tra quota theo tài khoản, thùng rác và ghi lịch sử.
 */
export function handleProfileFileOperation(
  state: DemoState,
  actor: UserResponse,
  deviceId: string,
  session: DemoSession,
  profile: DemoProfile,
  body: Record<string, unknown>,
): Response {
  const kind = String(body.kind ?? '');
  const requestId = typeof body.requestId === 'string' ? body.requestId : '';
  const serializedBody = JSON.stringify(body);
  const requestKey = `${profile.id}:${requestId}`;

  if (state.replay.has(requestKey)) {
    if (state.replay.get(requestKey) !== serializedBody) {
      return fail('Mã thao tác đã dùng cho yêu cầu khác.', 409);
    }
    return ok(state.snapshot(session, profile));
  }

  const file = profile.files.find(item => item.fileId === body.fileId);
  const folder = ['move', 'copy', 'restore'].includes(kind)
    ? String(body.targetFolder ?? file?.folder ?? 'Desktop')
    : kind === 'create'
      ? String(body.folder ?? 'Desktop')
      : String(file?.folder ?? body.folder ?? 'Desktop');
  const name = String(body.newName ?? body.name ?? file?.name ?? '').trim();
  const isDuplicate = (candidateName: string, targetFolder: string, ignoreId?: string) =>
    profile.files.some(
      existing =>
        existing.fileId !== ignoreId &&
        existing.folder === targetFolder &&
        existing.name.toLowerCase() === candidateName.toLowerCase(),
    );
  const content = String(body.contentBase64 ?? '');

  if (
    !['Desktop', 'Documents'].includes(folder) &&
    !(kind === 'list' && folder === 'RecycleBin') &&
    kind !== 'purge'
  ) {
    return fail('Thư mục không hợp lệ.');
  }

  if (kind === 'create' || kind === 'write') {
    try {
      if (atob(content).length > MAX_UPLOAD_FILE_BYTES) {
        return fail('Giới hạn kỹ thuật 8 MiB mỗi file.', 413);
      }
    } catch {
      return fail('Nội dung file không hợp lệ.');
    }
  }

  if (
    ['create', 'copy', 'restore'].includes(kind) &&
    actor.role === 'Employee' &&
    state.accountUsed(actor.id) >= state.accountLimit(actor.id)
  ) {
    return fail('Đã đạt giới hạn file của tài khoản.', 409);
  }

  if (['read', 'write', 'rename', 'move', 'copy', 'delete'].includes(kind) && !file) {
    return fail('Không tìm thấy file trong profile của bạn.', 404);
  }

  if (
    ['create', 'rename', 'copy'].includes(kind) &&
    (!isValidDemoFileName(name) || isDuplicate(name, folder, kind === 'rename' ? file?.fileId : undefined))
  ) {
    return fail('Tên file không hợp lệ hoặc đã tồn tại.', 409);
  }

  let readContent: string | undefined;
  let affectedFileId = file?.fileId ?? '';

  switch (kind) {
    case 'ensure':
    case 'list':
      break;
    case 'create': {
      const fileId = demoUid();
      affectedFileId = fileId;
      profile.files.push({
        fileId,
        name,
        folder,
        extension: name.slice(name.lastIndexOf('.')),
        sizeBytes: atob(content).length,
        content,
      });
      break;
    }
    case 'read':
      readContent = file!.content;
      break;
    case 'write':
      if (!EDITABLE_TEXT_EXT_REGEX.test(file!.name)) {
        return fail('Chỉ chỉnh sửa TXT/CSV trong demo.');
      }
      file!.content = content;
      file!.sizeBytes = atob(content).length;
      break;
    case 'rename':
      file!.name = name;
      file!.extension = name.slice(name.lastIndexOf('.'));
      break;
    case 'move':
      if (isDuplicate(file!.name, folder, file!.fileId)) {
        return fail('Tên file đã tồn tại ở thư mục đích.', 409);
      }
      file!.folder = folder;
      break;
    case 'copy': {
      const copyId = demoUid();
      affectedFileId = copyId;
      profile.files.push({ ...file!, fileId: copyId, name, folder });
      break;
    }
    case 'delete': {
      const trashCount = state.profiles
        .filter(item => item.userId === actor.id)
        .reduce((sum, item) => sum + item.trash.length, 0);
      if (actor.role === 'Employee' && trashCount >= 10) {
        return fail('Thùng rác đã đạt giới hạn (10 file). Vui lòng xóa vĩnh viễn hoặc khôi phục bớt file trước.', 409);
      }
      profile.files.splice(profile.files.indexOf(file!), 1);
      profile.trash.push(file!);
      break;
    }
    case 'restore': {
      const removed = profile.trash.find(item => item.fileId === body.fileId);
      if (!removed) {
        return fail('Không tìm thấy file trong thùng rác.', 404);
      }
      if (isDuplicate(removed.name, folder)) {
        return fail('Tên file đã tồn tại ở thư mục đích.', 409);
      }
      affectedFileId = removed.fileId;
      profile.trash.splice(profile.trash.indexOf(removed), 1);
      profile.files.push({ ...removed, folder });
      break;
    }
    case 'purge': {
      const removed = profile.trash.find(item => item.fileId === body.fileId);
      if (!removed) {
        return fail('Không tìm thấy file trong thùng rác.', 404);
      }
      affectedFileId = removed.fileId;
      profile.trash.splice(profile.trash.indexOf(removed), 1);
      break;
    }
    default:
      return fail('Thao tác chưa được hỗ trợ trong demo.', 400);
  }

  if (!['list', 'read', 'ensure'].includes(kind)) {
    const timestamp = demoNow();
    const fileName =
      kind === 'restore'
        ? profile.files.find(item => item.fileId === body.fileId)?.name ?? name
        : name;
    const events = state.fileHistory.get(deviceId) ?? [];
    events.unshift({ owner: actor.username, kind, fileName, completedAt: timestamp });
    state.fileHistory.set(deviceId, events);

    const auditAction = DEMO_FILE_AUDIT_ACTION[kind];
    if (auditAction) {
      const machine = state.assets.find(item => item.id === deviceId);
      const targetLabel = fileName
        ? `${fileName} · ${machine?.assetCode ?? deviceId}`
        : `${machine?.assetCode ?? deviceId}${machine ? ` · ${machine.name}` : ''}`;
      state.auditLogs.unshift({
        id: demoUid(),
        actorId: actor.id,
        actorName: actor.fullName,
        action: auditAction,
        resourceId: affectedFileId || demoUid(),
        targetLabel,
        details: machine ? `${machine.name} (${folder})` : folder,
        createdAt: timestamp,
      });
    }
  }

  if (requestId && !['list', 'read'].includes(kind)) {
    state.replay.set(requestKey, serializedBody);
  }

  return ok(state.snapshot(session, profile, readContent));
}
