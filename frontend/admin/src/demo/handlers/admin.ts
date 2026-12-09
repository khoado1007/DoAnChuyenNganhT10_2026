import type { AssetResponse, AssetType } from '../../types/asset';
import type { UserResponse, UserRole, UserStatus } from '../../types/auth';
import type { AdminFile } from '../../types/file';
import type { Software } from '../../types/machine-information';
import { fail, ok, paginate, type DemoRequestContext } from '../http';
import { demoNow, demoUid, type DemoAssignment, type DemoState } from '../state';

/** Xử lý toàn bộ nhóm endpoint dành riêng cho Quản trị viên trong chế độ demo. */
export function handleAdmin(state: DemoState, ctx: DemoRequestContext): Response | null {
  const actor = ctx.actor!;
  if (actor.role !== 'Admin') {
    return fail('Chức năng dành cho quản trị viên.', 403);
  }

  if (ctx.path === '/dashboard') {
    const activeTickets = state.tickets.filter(
      ticket => ticket.status === 'Open' || ticket.status === 'InProgress',
    );
    const nearQuotaAccounts = state.users.filter(user => {
      if (user.role !== 'Employee' || user.status !== 'Active') return false;
      const limit = state.accountLimit(user.id);
      if (limit <= 0) return false;
      return state.accountUsed(user.id) >= Math.ceil(limit * 0.8);
    }).length;

    return ok({
      users: state.users.length,
      assets: state.assets.length,
      assignedAssets: state.assets.filter(asset => asset.status === 'Assigned').length,
      agents: state.agents.length,
      profiles: state.profiles.length,
      availableAssets: state.assets.filter(asset => asset.status === 'Available').length,
      maintenanceAssets: state.assets.filter(asset => asset.status === 'UnderMaintenance').length,
      inactiveAssets: state.assets.filter(
        asset => asset.status === 'Retired' || asset.status === 'Disabled',
      ).length,
      lockedMachines: state.assets.filter(asset => asset.lockState && asset.lockState !== 'Unlocked')
        .length,
      openTickets: activeTickets.length,
      unassignedTickets: activeTickets.filter(ticket => !ticket.assignedToUserId).length,
      highPriorityOpenTickets: activeTickets.filter(
        ticket => ticket.priority === 'High' || ticket.priority === 'Critical',
      ).length,
      nearQuotaAccounts,
      recentOpenTickets: [...activeTickets]
        .sort((left, right) => right.createdAt.localeCompare(left.createdAt))
        .slice(0, 5)
        .map(ticket => ({
          id: ticket.id,
          ticketNumber: ticket.ticketNumber,
          title: ticket.title,
          priority: ticket.priority,
          status: ticket.status,
          createdByName: ticket.createdByName,
          assignedToName: ticket.assignedToName,
          createdAt: ticket.createdAt,
        })),
    });
  }

  if (ctx.path === '/admin/audit-log' && ctx.method === 'GET') {
    const from = ctx.url.searchParams.get('from') ?? '';
    const to = ctx.url.searchParams.get('to') ?? '';
    const action = ctx.url.searchParams.get('action') ?? '';
    const actorId = ctx.url.searchParams.get('actorId') ?? '';
    const filtered = state.auditLogs.filter(
      row =>
        (!action || row.action === action) &&
        (!actorId || row.actorId === actorId) &&
        (!from || row.createdAt >= from) &&
        (!to || row.createdAt <= to),
    );
    return ok(paginate(filtered, ctx.url, { defaultPageSize: 50, useSearch: false }));
  }

  if (ctx.path === '/admin/files' && ctx.method === 'GET') {
    const userId = ctx.url.searchParams.get('userId') ?? '';
    const assetId = ctx.url.searchParams.get('assetId') ?? '';
    const folder = ctx.url.searchParams.get('folder') ?? '';

    const liveFiles: AdminFile[] = state.profiles.flatMap(profile => {
      const owner = state.users.find(user => user.id === profile.userId);
      const asset = state.assets.find(item => item.id === profile.deviceId);
      return [
        ...profile.files,
        ...profile.trash.map(file => ({ ...file, folder: 'RecycleBin' })),
      ].map(file => ({
        id: file.fileId,
        profileId: profile.id,
        userId: profile.userId,
        userName: owner?.fullName ?? owner?.username ?? null,
        assetId: profile.deviceId,
        assetName: asset?.assetCode ?? asset?.name ?? null,
        folder: file.folder,
        name: file.name,
        extension: file.extension,
        sizeBytes: file.sizeBytes,
        storageBackend: 'Server',
      }));
    });

    const combined = [...liveFiles, ...state.seededAdminFiles];
    const filtered = combined.filter(
      row =>
        (!userId || row.userId === userId) &&
        (!assetId || row.assetId === assetId) &&
        (!folder || row.folder === folder),
    );
    return ok(paginate(filtered, ctx.url, { defaultPageSize: 50, useSearch: false }));
  }

  if (ctx.path === '/users' && ctx.method === 'GET') {
    return ok(paginate(state.users, ctx.url));
  }

  if (ctx.path === '/users' && ctx.method === 'POST') {
    const username = String(ctx.body.username ?? '')
      .trim()
      .replace(/^COMPANY\\/i, '');
    if (!username || state.users.some(user => user.username.toLowerCase() === username.toLowerCase())) {
      return fail('Tên đăng nhập đã tồn tại hoặc không hợp lệ.');
    }
    const user: UserResponse = {
      id: demoUid(),
      username,
      fullName: String(ctx.body.fullName ?? ''),
      email: String(ctx.body.email ?? ''),
      role: ctx.body.role === 'Technician' ? 'Technician' : 'Employee',
      department: String(ctx.body.department ?? ''),
      status: 'Active',
      createdAt: demoNow(),
    };
    state.users.push(user);
    state.passwords.set(user.id, String(ctx.body.password ?? ''));
    state.auditLogs.unshift({
      id: demoUid(),
      actorId: actor.id,
      actorName: actor.fullName,
      action: 'UserCreated',
      resourceId: user.id,
      targetLabel: `${user.username} · ${user.fullName}`,
      details: `Vai trò: ${user.role}`,
      createdAt: demoNow(),
    });
    return ok(user);
  }

  if (ctx.path.startsWith('/users/') && ctx.method === 'PUT') {
    const userId = decodeURIComponent(ctx.path.split('/')[2] ?? '');
    const user = state.users.find(item => item.id === userId);
    if (!user || user.role === 'Admin') {
      return fail('Không chỉnh sửa tài khoản này.', 403);
    }
    const prevRole = user.role;
    const prevStatus = user.status;
    Object.assign(user, {
      email: String(ctx.body.email ?? user.email),
      fullName: String(ctx.body.fullName ?? user.fullName),
      department: String(ctx.body.department ?? user.department),
      role: (ctx.body.role as UserRole) ?? user.role,
      status: (ctx.body.status as UserStatus) ?? user.status,
    });
    const changes: string[] = [];
    if (prevRole !== user.role) changes.push(`Vai trò: ${prevRole} → ${user.role}`);
    if (prevStatus !== user.status) changes.push(`Trạng thái: ${prevStatus} → ${user.status}`);
    state.auditLogs.unshift({
      id: demoUid(),
      actorId: actor.id,
      actorName: actor.fullName,
      action: 'UserUpdated',
      resourceId: user.id,
      targetLabel: `${user.username} · ${user.fullName}`,
      details: changes.length ? changes.join('; ') : 'Cập nhật thông tin hồ sơ',
      createdAt: demoNow(),
    });
    return ok(user);
  }

  if (ctx.path === '/assets/search') {
    const statusFilter = ctx.url.searchParams.get('status');
    const filtered = state.assets.filter(asset => !statusFilter || asset.status === statusFilter);
    return ok(paginate(filtered, ctx.url));
  }

  if (ctx.path === '/assets' && ctx.method === 'GET') {
    return ok(state.assets);
  }

  if (ctx.path === '/assets/software/bulk' && ctx.method === 'POST') {
    const ids = ctx.body.assetIds as string[];
    const inputs = ctx.body.software as Software[];
    if (
      !Array.isArray(ids) ||
      ids.length < 1 ||
      ids.length > 50 ||
      new Set(ids).size !== ids.length ||
      !Array.isArray(inputs) ||
      !inputs.length ||
      inputs.length > 200 ||
      inputs.some(item => !item?.name?.trim() || !['App', 'Service'].includes(item.kind ?? '') || item.id)
    ) {
      return fail('Danh sách máy hoặc phần mềm không hợp lệ.');
    }

    const machines: { assetId: string; assetName: string; added: number; skipped: number }[] = [];
    const updates = new Map<string, Software[]>();
    for (const id of ids) {
      const asset = state.assets.find(item => item.id === id);
      if (!asset) {
        return fail('Không tìm thấy tài sản.', 404);
      }
      const software = [...state.information(asset).software];
      let added = 0;
      for (const input of inputs) {
        const name = input.name.trim();
        const exists = software.some(
          existing => existing.kind === input.kind && existing.name.trim().toLowerCase() === name.toLowerCase(),
        );
        if (exists) continue;
        software.push({ ...input, id: demoUid(), name });
        added++;
      }
      if (software.length > 200) {
        return fail('Máy vượt giới hạn 200 phần mềm.');
      }
      if (added) {
        updates.set(id, software);
      }
      machines.push({ assetId: id, assetName: asset.name, added, skipped: inputs.length - added });
    }
    for (const [id, software] of updates) {
      state.specifications.set(id, { ...state.specifications.get(id), software, revision: demoUid() });
    }
    return ok({
      machines,
      added: machines.reduce((sum, item) => sum + item.added, 0),
      skipped: machines.reduce((sum, item) => sum + item.skipped, 0),
    });
  }

  if (ctx.path === '/assets' && ctx.method === 'POST') {
    const assetCode = String(ctx.body.assetCode ?? '');
    if (
      !assetCode.trim() ||
      state.assets.some(asset => asset.assetCode.toLowerCase() === assetCode.toLowerCase())
    ) {
      return fail('Mã tài sản không hợp lệ hoặc đã tồn tại.');
    }
    const asset: AssetResponse = {
      id: demoUid(),
      assetCode,
      name: String(ctx.body.name ?? ''),
      type: (ctx.body.type as AssetType) ?? 'Desktop',
      status: 'Available',
      serialNumber: String(ctx.body.serialNumber ?? ''),
      manufacturer: String(ctx.body.manufacturer ?? ''),
      model: String(ctx.body.model ?? ''),
      location: String(ctx.body.location ?? ''),
      notes: String(ctx.body.notes ?? ''),
      createdAt: demoNow(),
      updatedAt: null,
    };
    state.assets.push(asset);
    return ok(asset);
  }

  const assetMatch = ctx.path.match(
    /^\/assets\/([^/]+)(?:\/(specification|access|assignments|assign|return|revoke)(?:\/([^/]+))?)?$/,
  );
  if (assetMatch) {
    const [, rawId, action, rawUserId] = assetMatch;
    const id = decodeURIComponent(rawId);
    const asset = state.assets.find(item => item.id === id);
    if (!asset) {
      return fail('Không tìm thấy tài sản.', 404);
    }
    if (!action) {
      if (ctx.method === 'PUT') {
        Object.assign(asset, ctx.body, { updatedAt: demoNow() });
      }
      return ok(asset);
    }
    if (action === 'specification') {
      if (ctx.method === 'PUT') {
        const current = state.information(asset);
        if ((ctx.body.revision ?? '0') !== current.revision) {
          return fail('Cấu hình đã thay đổi. Vui lòng tải lại.', 409);
        }
        const software = (ctx.body.software ?? []) as Software[];
        if (
          software.some(
            item => item.id && !current.software.some(existing => existing.id === item.id),
          )
        ) {
          return fail('Phần mềm đã thay đổi.', 409);
        }
        state.specifications.set(id, {
          ...ctx.body,
          revision: demoUid(),
          software: software.map(item => ({ ...item, id: item.id ?? demoUid() })),
        });
      }
      return ok(state.information(asset));
    }
    if (action === 'access') {
      if (ctx.method === 'GET') {
        return ok(
          state.users
            .filter(user => state.grants.has(`${id}:${user.id}`))
            .map(user => ({ userId: user.id, username: user.username, fullName: user.fullName })),
        );
      }
      const userId = rawUserId ? decodeURIComponent(rawUserId) : '';
      if (ctx.method === 'DELETE') {
        state.grants.delete(`${id}:${userId}`);
        for (let index = state.sessions.length - 1; index >= 0; index--) {
          if (state.sessions[index].deviceId === id && state.sessions[index].userId === userId) {
            state.sessions.splice(index, 1);
          }
        }
      } else if (
        ctx.method === 'PUT' &&
        state.users.some(user => user.id === userId && user.role === 'Employee' && user.status === 'Active')
      ) {
        state.grants.add(`${id}:${userId}`);
      } else {
        return fail('Nhân viên không hợp lệ.');
      }
      return ok(true);
    }
    if (action === 'assignments') {
      return ok(state.assignments.filter(item => item.assetId === id));
    }
    if (action === 'assign') {
      const user = state.users.find(
        item => item.id === ctx.body.userId && item.role === 'Employee' && item.status === 'Active',
      );
      if (!user || asset.status !== 'Available') {
        return fail('Không thể cấp phát tài sản.');
      }
      const assignment: DemoAssignment = {
        id: demoUid(),
        assetId: id,
        userId: user.id,
        username: user.username,
        status: 'Active',
        assignedAt: demoNow(),
        assignedBy: actor.username,
        notes: String(ctx.body.notes ?? ''),
        returnedAt: null,
        closedBy: null,
        closeNotes: null,
      };
      state.assignments.push(assignment);
      asset.status = 'Assigned';
      state.auditLogs.unshift({
        id: demoUid(),
        actorId: actor.id,
        actorName: actor.fullName,
        action: 'AssetAssigned',
        resourceId: asset.id,
        targetLabel: `${asset.assetCode} · ${asset.name}`,
        details: `Bàn giao cho ${user.username} (${user.fullName})`,
        createdAt: demoNow(),
      });
      return ok(assignment);
    }

    const assignment = state.assignments.find(
      item => item.id === ctx.body.assignmentId && item.assetId === id && item.status === 'Active',
    );
    if (!assignment) {
      return fail('Lượt cấp phát không còn hoạt động.');
    }
    Object.assign(assignment, {
      status: action === 'revoke' ? 'Revoked' : 'Returned',
      returnedAt: demoNow(),
      closedBy: actor.username,
      closeNotes: String(ctx.body.notes ?? ''),
    });
    asset.status = 'Available';
    if (action === 'revoke') {
      for (const key of state.grants) {
        if (key.startsWith(`${id}:`)) {
          state.grants.delete(key);
        }
      }
      for (let index = state.sessions.length - 1; index >= 0; index--) {
        if (state.sessions[index].deviceId === id) {
          state.sessions.splice(index, 1);
        }
      }
    }
    state.auditLogs.unshift({
      id: demoUid(),
      actorId: actor.id,
      actorName: actor.fullName,
      action: action === 'revoke' ? 'AssetRevoked' : 'AssetReturned',
      resourceId: asset.id,
      targetLabel: `${asset.assetCode} · ${asset.name}`,
      details: `${action === 'revoke' ? 'Thu hồi' : 'Hoàn trả'} từ ${assignment.username}`,
      createdAt: demoNow(),
    });
    return ok(assignment);
  }

  if (ctx.path === '/profiles') {
    const employeeProfiles = state.profiles
      .filter(profile => state.users.find(user => user.id === profile.userId)?.role === 'Employee')
      .map(profile => ({
        profileId: profile.id,
        userId: profile.userId,
        username: state.users.find(user => user.id === profile.userId)?.username,
        deviceId: profile.deviceId,
        deviceName: state.assets.find(asset => asset.id === profile.deviceId)?.name,
        maxFiles: state.accountLimit(profile.userId),
        usedFiles: profile.files.length,
        storageBackend: 'Server',
      }));
    return ok(employeeProfiles);
  }

  if (/^\/profiles\/[^/]+\/quota$/.test(ctx.path) && ctx.method === 'PUT') {
    const profileId = decodeURIComponent(ctx.path.split('/')[2] ?? '');
    const profile = state.profiles.find(item => item.id === profileId);
    if (!profile) {
      return fail('Không tìm thấy profile.', 404);
    }
    const maxFiles = ctx.body.maxFiles;
    if (typeof maxFiles !== 'number' || !Number.isInteger(maxFiles) || maxFiles < 0 || maxFiles > 10000) {
      return fail('Quota phải là số nguyên từ 0 đến 10000.');
    }
    const previousLimit = state.accountLimit(profile.userId);
    const owner = state.users.find(user => user.id === profile.userId);
    state.limits.set(profile.userId, maxFiles);
    state.auditLogs.unshift({
      id: demoUid(),
      actorId: actor.id,
      actorName: actor.fullName,
      action: 'ProfileQuotaUpdated',
      resourceId: profile.id,
      targetLabel: owner ? `${owner.username} · ${owner.fullName}` : profile.userId,
      details: `Hạn mức: ${previousLimit} → ${maxFiles} file`,
      createdAt: demoNow(),
    });
    return ok(true);
  }

  if (ctx.path === '/agents') {
    return ok(state.agents);
  }

  if (/^\/agents\/[^/]+\/disable$/.test(ctx.path)) {
    const agentId = decodeURIComponent(ctx.path.split('/')[2] ?? '');
    const agent = state.agents.find(item => item.id === agentId);
    if (agent) {
      agent.policy = 'disabled';
    }
    return ok(true);
  }

  if (ctx.path === '/agents/enrollment-tokens' || ctx.path === '/agents/recovery-tokens') {
    return ok({
      token: `DEMO-NOT-A-REAL-CREDENTIAL-${demoUid()}`,
      expiresAt: new Date(Date.now() + 15 * 60000).toISOString(),
    });
  }

  return null;
}
