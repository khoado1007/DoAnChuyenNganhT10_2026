import { isSimulatableAssetType, UNAVAILABLE_MACHINE_STATUSES } from '../../constants/assets';
import { fail, ok, paginate, type DemoRequestContext } from '../http';
import { demoNow, demoUid, type DemoState } from '../state';
import { handleProfileFileOperation } from './files';

/** Trả danh sách máy khả dụng công khai (`GET /machines`) trong chế độ demo. */
export function handlePublicMachines(state: DemoState, ctx: DemoRequestContext): Response | null {
  if (ctx.path !== '/machines') return null;
  const available = state.assets
    .filter(
      asset =>
        isSimulatableAssetType(asset.type) && !UNAVAILABLE_MACHINE_STATUSES.includes(asset.status),
    )
    .map(asset => ({
      id: asset.id,
      assetCode: asset.assetCode,
      name: asset.name,
      mode: 'simulated',
      locked: Boolean(asset.lockState && asset.lockState !== 'Unlocked'),
    }));
  return ok(available);
}

/** Xử lý khóa/mở khóa máy, phiên máy, cấu hình, lịch sử file, gỡ phần mềm và thao tác file. */
export function handleAuthenticatedMachines(
  state: DemoState,
  ctx: DemoRequestContext,
): Response | null {
  const actor = ctx.actor!;
  const lockMatch = ctx.path.match(/^\/machines\/([^/]+)\/(lock|unlock)$/);
  if (lockMatch) {
    if (actor.role !== 'Admin') {
      return fail('Chỉ Quản trị viên mới có quyền khóa hoặc mở khóa máy.', 403);
    }
    const [, rawDeviceId, lockAction] = lockMatch;
    const deviceId = decodeURIComponent(rawDeviceId);
    const device = state.assets.find(asset => asset.id === deviceId);
    if (!device) {
      return fail('Không tìm thấy tài sản.', 404);
    }

    const employeeProfiles = state.profiles.filter(
      profile =>
        profile.deviceId === deviceId &&
        state.users.find(user => user.id === profile.userId)?.role === 'Employee',
    );
    const countEncrypted = () =>
      employeeProfiles.reduce(
        (count, profile) =>
          count + [...profile.files, ...profile.trash].filter(file => file.encrypted).length,
        0,
      );
    const lockPayload = () => ({
      assetId: device.id,
      lockState: device.lockState ?? 'Unlocked',
      locked: Boolean(device.lockState && device.lockState !== 'Unlocked'),
      lockedAt: device.lockedAt ?? null,
      lockedById: actor.id,
      lockedByName: actor.fullName,
      reason: device.lockReason ?? null,
      encryptedFiles: countEncrypted(),
    });

    if (lockAction === 'lock' && ctx.method === 'GET') {
      return ok(lockPayload());
    }
    if (lockAction === 'lock' && ctx.method === 'POST') {
      // Đóng ngay mọi phiên nhân viên đang mở trên máy bị khóa.
      for (let index = state.sessions.length - 1; index >= 0; index--) {
        const owner = state.users.find(user => user.id === state.sessions[index].userId);
        if (state.sessions[index].deviceId === deviceId && owner?.role === 'Employee') {
          state.sessions.splice(index, 1);
        }
      }
      for (const profile of employeeProfiles) {
        for (const file of [...profile.files, ...profile.trash]) {
          if (!file.encrypted) {
            file.content = btoa(`ENC:${file.content}`);
            file.encrypted = true;
          }
        }
      }
      const timestamp = demoNow();
      device.lockState = 'Locked';
      device.lockedAt = timestamp;
      device.lockReason = typeof ctx.body.reason === 'string' ? ctx.body.reason.trim() || null : null;
      device.updatedAt = timestamp;
      state.auditLogs.unshift({
        id: demoUid(),
        actorId: actor.id,
        actorName: actor.fullName,
        action: 'MachineLocked',
        resourceId: device.id,
        targetLabel: `${device.assetCode} · ${device.name}`,
        details: device.lockReason,
        createdAt: timestamp,
      });
      return ok(lockPayload());
    }
    if (lockAction === 'unlock' && ctx.method === 'POST') {
      for (const profile of employeeProfiles) {
        for (const file of [...profile.files, ...profile.trash]) {
          if (file.encrypted) {
            file.content = atob(file.content).replace(/^ENC:/, '');
            file.encrypted = false;
          }
        }
      }
      const timestamp = demoNow();
      const previousReason = device.lockReason;
      device.lockState = 'Unlocked';
      device.lockedAt = null;
      device.lockReason = null;
      device.updatedAt = timestamp;
      state.auditLogs.unshift({
        id: demoUid(),
        actorId: actor.id,
        actorName: actor.fullName,
        action: 'MachineUnlocked',
        resourceId: device.id,
        targetLabel: `${device.assetCode} · ${device.name}`,
        details: previousReason ? `Gỡ khóa (lý do trước: ${previousReason})` : null,
        createdAt: timestamp,
      });
      return ok(lockPayload());
    }
  }

  const machineMatch = ctx.path.match(
    /^\/machines\/([^/]+)\/(sessions|page|profile|information|file-details|logout|files\/operations|software\/([^/]+)\/remove)$/,
  );
  if (!machineMatch) return null;

  const [, rawDeviceId, action, rawSoftwareId] = machineMatch;
  const deviceId = decodeURIComponent(rawDeviceId);
  const device = state.assets.find(asset => asset.id === deviceId);
  if (!device || UNAVAILABLE_MACHINE_STATUSES.includes(device.status)) {
    return fail('Thiết bị không khả dụng.', 403);
  }
  if (device.lockState && device.lockState !== 'Unlocked' && actor.role === 'Employee') {
    return fail(
      'Máy đang bị khóa bởi Quản trị viên. Chỉ tài khoản quản trị mới được sử dụng.',
      423,
    );
  }
  if (action === 'page') {
    return new Response(null, { status: 204 });
  }

  let profile = state.profiles.find(item => item.userId === actor.id && item.deviceId === deviceId);
  if (action === 'sessions') {
    const otherSession = state.sessions.find(
      item => item.deviceId === deviceId && item.userId !== actor.id,
    );
    if (otherSession) {
      return fail('Máy đang có phiên của người khác. Hãy đăng xuất phiên đó trước.', 409);
    }
    if (!profile) {
      profile = { id: demoUid(), userId: actor.id, deviceId, files: [], trash: [] };
      state.profiles.push(profile);
    }
    let session = state.sessions.find(
      item => item.deviceId === deviceId && item.userId === actor.id,
    );
    if (!session) {
      session = { id: demoUid(), userId: actor.id, deviceId, profileId: profile.id };
      state.sessions.push(session);
    }
    return ok(state.snapshot(session, profile));
  }

  const session = state.sessions.find(
    item =>
      item.id === ctx.headers.get('X-Device-Session') &&
      item.deviceId === deviceId &&
      item.userId === actor.id,
  );
  if (!session || !profile) {
    return fail('Phiên trên máy không còn hiệu lực.', 403);
  }
  if (action === 'logout') {
    state.sessions.splice(state.sessions.indexOf(session), 1);
    return ok(true);
  }
  if (action === 'profile') {
    return ok(state.snapshot(session, profile));
  }
  if (action === 'information') {
    return ok(state.employeeInfo(device));
  }
  if (action === 'file-details') {
    const visibleProfiles = state.profiles.filter(
      item =>
        item.deviceId === deviceId && (actor.role !== 'Employee' || item.userId === actor.id),
    );
    const files = visibleProfiles
      .flatMap(item => {
        const owner = state.users.find(user => user.id === item.userId)?.username ?? '';
        return [...item.files, ...item.trash.map(file => ({ ...file, folder: 'RecycleBin' }))].map(
          ({ name, folder, extension, sizeBytes }) => ({ name, folder, extension, sizeBytes, owner }),
        );
      })
      .sort((a, b) => a.name.localeCompare(b.name) || a.owner.localeCompare(b.owner));

    const historyRows = (state.fileHistory.get(deviceId) ?? []).filter(
      ev => actor.role !== 'Employee' || ev.owner === actor.username,
    );

    const detailsPage = <T extends object>(rows: T[], queryKey: string) => {
      const params = new URL(ctx.url.origin);
      const maxPage = Math.max(1, Math.ceil(rows.length / 10));
      const requested = Number(ctx.url.searchParams.get(queryKey)) || 1;
      params.searchParams.set('page', String(Math.min(requested, maxPage)));
      return paginate(rows, params, { defaultPageSize: 10, useSearch: false });
    };

    return ok({
      files: detailsPage(files, 'filesPage'),
      history: detailsPage(historyRows, 'historyPage'),
    });
  }

  if (rawSoftwareId) {
    if (ctx.method !== 'POST') {
      return fail('Thao tác không hợp lệ.', 405);
    }
    const softwareId = decodeURIComponent(rawSoftwareId);
    const attempts = (state.approvalAttempts.get(actor.id) ?? []).filter(
      time => Date.now() - time < 60000,
    );
    if (attempts.length >= 5) {
      return fail('Quá nhiều yêu cầu. Vui lòng thử lại sau.', 429);
    }
    state.approvalAttempts.set(actor.id, [...attempts, Date.now()]);

    const adminUsername = String(ctx.body.adminUsername ?? '')
      .trim()
      .replace(/^COMPANY\\/i, '')
      .toLowerCase();
    const admin = state.users.find(
      user =>
        user.role === 'Admin' &&
        user.status === 'Active' &&
        user.username.toLowerCase() === adminUsername,
    );
    if (!admin || state.passwords.get(admin.id) !== ctx.body.adminPassword) {
      return fail('Không thể xác nhận tài khoản Admin.', 403);
    }

    const spec = state.information(device);
    if (spec.revision !== ctx.body.revision) {
      return fail('Cấu hình đã thay đổi. Vui lòng tải lại.', 409);
    }
    if (!spec.software.some(item => item.id === softwareId)) {
      return fail('Không tìm thấy phần mềm.', 404);
    }
    state.specifications.set(deviceId, {
      ...state.specifications.get(deviceId),
      software: spec.software.filter(item => item.id !== softwareId),
      revision: demoUid(),
    });
    return ok(state.employeeInfo(device));
  }

  return handleProfileFileOperation(state, actor, deviceId, session, profile, ctx.body);
}
