import type { AgentResponse } from '../types/agent';
import type { AssetResponse } from '../types/asset';
import type { AssignmentStatus } from '../types/assignment';
import type { UserResponse } from '../types/auth';
import type { AdminFile, AuditLogRow } from '../types/file';
import type { MachineFileEvent, MachineProfile, ProfileFile } from '../types/machine';
import type { MachineInformation, MachineSpecification } from '../types/machine-information';
import type {
  TicketCategory,
  TicketComment,
  TicketHistory,
  TicketPriority,
  TicketStatus,
} from '../types/ticket';
import { createUuid } from '../utils/uuid';

/** File lưu trong bộ nhớ demo (kèm nội dung Base64 và cờ mã hóa khi khóa máy). */
export interface DemoFile extends ProfileFile {
  content: string;
  encrypted?: boolean;
}

/** Profile cá nhân gắn với một cặp `(userId, deviceId)` trong bộ nhớ demo. */
export interface DemoProfile {
  id: string;
  userId: string;
  deviceId: string;
  files: DemoFile[];
  trash: DemoFile[];
}

/** Phiên đăng nhập máy đang hoạt động trong bộ nhớ demo. */
export interface DemoSession {
  id: string;
  userId: string;
  deviceId: string;
  profileId: string;
}

/** Bản ghi cấp phát tài sản trong bộ nhớ demo. */
export interface DemoAssignment {
  id: string;
  assetId: string;
  userId: string;
  username: string;
  status: AssignmentStatus;
  assignedAt: string;
  assignedBy: string;
  notes: string;
  returnedAt: string | null;
  closedBy: string | null;
  closeNotes: string | null;
}

/** Bản ghi ticket đầy đủ trong bộ nhớ demo. */
export interface DemoTicket {
  id: string;
  ticketNumber: string;
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
  status: TicketStatus;
  createdByUserId: string;
  createdByName: string;
  assignedToUserId: string | null;
  assignedToName: string | null;
  assetId: string | null;
  assetCode: string | null;
  assetName: string | null;
  createdAt: string;
  updatedAt: string | null;
  resolvedAt: string | null;
  resolution: string | null;
  comments: TicketComment[];
  history: TicketHistory[];
}

/** Sinh UUID mới cho bản ghi demo. */
export const demoUid = (): string => createUuid();

/** Lấy mốc thời gian UTC hiện tại dạng ISO 8601. */
export const demoNow = (): string => new Date().toISOString();

/** Ánh xạ loại thao tác file trên máy sang mã action trong nhật ký quản trị. */
export const DEMO_FILE_AUDIT_ACTION: Record<string, string> = {
  create: 'ServerFileCreate',
  write: 'ServerFileWrite',
  rename: 'ServerFileRename',
  copy: 'ServerFileCopy',
  move: 'ServerFileMove',
  delete: 'ServerFileDelete',
  restore: 'ServerFileRestore',
  purge: 'ServerFilePurge',
};

/** Kho trạng thái trong bộ nhớ của phiên xem trước demo (tự đặt lại khi tải lại trang). */
export interface DemoState {
  users: UserResponse[];
  passwords: Map<string, string>;
  assets: AssetResponse[];
  specifications: Map<string, Partial<MachineSpecification>>;
  approvalAttempts: Map<string, number[]>;
  profiles: DemoProfile[];
  limits: Map<string, number>;
  fileHistory: Map<string, MachineFileEvent[]>;
  sessions: DemoSession[];
  grants: Set<string>;
  assignments: DemoAssignment[];
  tickets: DemoTicket[];
  ticketSequence: number;
  agents: AgentResponse[];
  replay: Map<string, string>;
  auditLogs: AuditLogRow[];
  seededAdminFiles: AdminFile[];
  accountLimit: (userId: string) => number;
  accountUsed: (userId: string) => number;
  information: (asset: AssetResponse) => MachineInformation;
  employeeInfo: (asset: AssetResponse) => MachineInformation;
  snapshot: (session: DemoSession, profile: DemoProfile, contentBase64?: string) => MachineProfile;
}

/** Khởi tạo dữ liệu mẫu ban đầu và các hàm tính toán dùng chung cho máy chủ demo. */
export function createDemoState(): DemoState {
  const now = demoNow();
  const users: UserResponse[] = [
    {
      id: 'demo-admin',
      username: 'admin',
      fullName: 'Nguyễn Minh Quân',
      email: 'admin@company.demo',
      department: 'Công nghệ thông tin',
      role: 'Admin',
      status: 'Active',
      createdAt: now,
    },
    {
      id: 'demo-khoa',
      username: 'khoa',
      fullName: 'Trần Đăng Khoa',
      email: 'khoa@company.demo',
      department: 'Phát triển sản phẩm',
      role: 'Employee',
      status: 'Active',
      createdAt: now,
    },
    {
      id: 'demo-an',
      username: 'an',
      fullName: 'Nguyễn Hoài An',
      email: 'an@company.demo',
      department: 'Kế toán',
      role: 'Employee',
      status: 'Active',
      createdAt: now,
    },
    {
      id: 'demo-tech',
      username: 'linh',
      fullName: 'Phạm Thùy Linh',
      email: 'linh@company.demo',
      department: 'Hỗ trợ kỹ thuật',
      role: 'Technician',
      status: 'Active',
      createdAt: now,
    },
  ];

  const passwords = new Map(users.map(user => [user.id, 'Demo@12345']));

  const assets: AssetResponse[] = [
    {
      id: 'pc-001',
      assetCode: 'PC-001',
      name: 'Máy trạm phòng Sản phẩm',
      type: 'Desktop',
      status: 'Assigned',
      serialNumber: 'DEMO-DL-2026-01',
      manufacturer: 'Dell',
      model: 'OptiPlex 7010',
      location: 'Tầng 2 · Phòng Sản phẩm',
      notes: 'Thiết bị dùng chung cho nhân viên đang hoạt động.',
      createdAt: now,
      updatedAt: null,
    },
    {
      id: 'pc-002',
      assetCode: 'PC-002',
      name: 'Máy trạm mô phỏng',
      type: 'Desktop',
      status: 'Available',
      serialNumber: 'DEMO-SIM-002',
      manufacturer: 'Simulation',
      model: 'Virtual Workstation',
      location: 'Phòng thực hành',
      notes: 'Máy mô phỏng cho bài trình diễn.',
      createdAt: now,
      updatedAt: null,
    },
    {
      id: 'pc-003',
      assetCode: 'PC-003',
      name: 'Laptop phòng Kế toán',
      type: 'Laptop',
      status: 'Available',
      serialNumber: 'DEMO-LN-2026-03',
      manufacturer: 'Lenovo',
      model: 'ThinkPad E14',
      location: 'Tầng 1 · Phòng Kế toán',
      notes: '',
      createdAt: now,
      updatedAt: null,
    },
  ];

  const specifications = new Map<string, Partial<MachineSpecification>>();
  const profiles: DemoProfile[] = [];
  const limits = new Map<string, number>();

  const accountLimit = (userId: string) => limits.get(userId) ?? 10;
  const accountUsed = (userId: string) =>
    profiles.reduce((sum, profile) => sum + (profile.userId === userId ? profile.files.length : 0), 0);

  const information = (asset: AssetResponse): MachineInformation => {
    const spec = specifications.get(asset.id);
    return {
      assetId: asset.id,
      assetCode: asset.assetCode,
      name: asset.name,
      serialNumber: asset.serialNumber,
      manufacturer: asset.manufacturer,
      model: asset.model,
      createdAt: asset.createdAt,
      updatedAt: asset.updatedAt,
      revision: spec?.revision ?? '0',
      operatingSystem: spec?.operatingSystem ?? null,
      processor: spec?.processor ?? null,
      memoryGb: spec?.memoryGb ?? null,
      diskTotalGb: spec?.diskTotalGb ?? null,
      diskFreeGb: spec?.diskFreeGb ?? null,
      diskEncryption: spec?.diskEncryption ?? null,
      collectorVersion: spec?.collectorVersion ?? null,
      privateIp: spec?.privateIp ?? null,
      publicIp: spec?.publicIp ?? null,
      lastRestartedAt: spec?.lastRestartedAt ?? null,
      software: spec?.software ?? [],
      status: 'simulated',
    };
  };

  // Ẩn `filePath` phần mềm khi trả dữ liệu cho không gian làm việc nhân viên.
  const employeeInfo = (asset: AssetResponse): MachineInformation => {
    const info = information(asset);
    return {
      ...info,
      software: info.software.map(item => ({ ...item, filePath: null })),
    };
  };

  const snapshot = (
    session: DemoSession,
    profile: DemoProfile,
    contentBase64?: string,
  ): MachineProfile => {
    const owner = users.find(user => user.id === session.userId)!;
    const exempt = owner.role !== 'Employee';
    const used = accountUsed(profile.userId);
    const limit = accountLimit(profile.userId);
    return {
      sessionId: session.id,
      deviceId: session.deviceId,
      profileId: profile.id,
      domainId: `COMPANY\\${owner.username}`,
      deviceName: assets.find(asset => asset.id === session.deviceId)!.name,
      files: [
        ...profile.files,
        ...profile.trash.map(file => ({ ...file, folder: 'RecycleBin' })),
      ].map(({ content: _content, encrypted: _encrypted, ...file }) => file),
      quota: {
        maxFiles: exempt ? 0 : limit,
        usedFiles: used,
        reservedFiles: 0,
        remainingFiles: exempt ? 999999 : Math.max(0, limit - used),
        overQuota: !exempt && used > limit,
        exempt,
      },
      contentBase64,
    };
  };

  const tickets: DemoTicket[] = [
    {
      id: demoUid(),
      ticketNumber: 'TKT-2026-0001',
      title: 'Máy trạm không kết nối được mạng nội bộ',
      description:
        'Từ sáng nay máy PC-001 không mở được thư mục dùng chung. Đã thử khởi động lại máy nhưng vẫn lỗi.',
      category: 'Network',
      priority: 'High',
      status: 'Open',
      createdByUserId: 'demo-khoa',
      createdByName: 'Trần Đăng Khoa',
      assignedToUserId: null,
      assignedToName: null,
      assetId: 'pc-001',
      assetCode: 'PC-001',
      assetName: 'Máy trạm phòng Sản phẩm',
      createdAt: new Date(Date.now() - 3 * 3600000).toISOString(),
      updatedAt: null,
      resolvedAt: null,
      resolution: null,
      comments: [],
      history: [],
    },
    {
      id: demoUid(),
      ticketNumber: 'TKT-2026-0002',
      title: 'Cần cài thêm công cụ đọc PDF',
      description: 'Máy laptop phòng Kế toán chưa có phần mềm đọc PDF để xem chứng từ.',
      category: 'Software',
      priority: 'Medium',
      status: 'Resolved',
      createdByUserId: 'demo-an',
      createdByName: 'Nguyễn Hoài An',
      assignedToUserId: 'demo-tech',
      assignedToName: 'Phạm Thùy Linh',
      assetId: 'pc-003',
      assetCode: 'PC-003',
      assetName: 'Laptop phòng Kế toán',
      createdAt: new Date(Date.now() - 2 * 86400000).toISOString(),
      updatedAt: new Date(Date.now() - 86400000).toISOString(),
      resolvedAt: new Date(Date.now() - 86400000).toISOString(),
      resolution: 'Đã cài trình đọc PDF và kiểm tra mở chứng từ mẫu.',
      comments: [
        {
          id: demoUid(),
          authorUsername: 'an',
          content: 'Nhờ bộ phận CNTT hỗ trợ giúp em.',
          isInternal: false,
          createdAt: new Date(Date.now() - 2 * 86400000).toISOString(),
        },
        {
          id: demoUid(),
          authorUsername: 'admin',
          content: 'Đã xử lý, em kiểm tra lại giúp nhé.',
          isInternal: false,
          createdAt: new Date(Date.now() - 86400000).toISOString(),
        },
      ],
      history: [
        {
          fromStatus: 'Open',
          toStatus: 'InProgress',
          changedByUsername: 'admin',
          note: 'Đã tiếp nhận',
          changedAt: new Date(Date.now() - 2 * 86400000 + 3600000).toISOString(),
        },
        {
          fromStatus: 'InProgress',
          toStatus: 'Resolved',
          changedByUsername: 'admin',
          note: null,
          changedAt: new Date(Date.now() - 86400000).toISOString(),
        },
      ],
    },
  ];

  const agents: AgentResponse[] = assets.slice(0, 2).map((asset, index) => ({
    id: `agent-${index}`,
    assetId: asset.id,
    assetCode: asset.assetCode,
    assetStatus: asset.status,
    instanceId: `DEMO-${index + 1}`,
    policy: 'active',
    mode: index === 0 ? 'real' : 'simulated',
    hostname: asset.assetCode,
    os: 'Windows 11 · dữ liệu demo',
    cpu: 'Intel Core i5',
    ramBytes: 16 * 1024 ** 3,
    agentVersion: 'Demo UI',
    revokedAt: null,
    revokedReason: null,
  }));

  // Dữ liệu nhật ký kiểm toán mẫu phục vụ trang AuditLogPage ở chế độ demo.
  const auditLogs: AuditLogRow[] = [
    {
      id: 'demo-audit-0',
      actorId: 'demo-admin',
      actorName: 'Nguyễn Minh Quân',
      action: 'AssetAssigned',
      resourceId: 'pc-001',
      targetLabel: 'PC-001 · Máy trạm phòng Sản phẩm',
      details: 'Bàn giao cho khoa (Trần Đăng Khoa)',
      createdAt: new Date(Date.now() - 1800000).toISOString(),
    },
    {
      id: 'demo-audit-1',
      actorId: 'demo-khoa',
      actorName: 'Trần Đăng Khoa',
      action: 'ServerFileCreate',
      resourceId: 'f1000001-demo-audit',
      targetLabel: 'bao_cao.docx · PC-001',
      details: 'Máy trạm phòng Sản phẩm (Desktop)',
      createdAt: new Date(Date.now() - 3600000).toISOString(),
    },
    {
      id: 'demo-audit-2',
      actorId: 'demo-an',
      actorName: 'Nguyễn Hoài An',
      action: 'ServerFileWrite',
      resourceId: 's1000002-demo-audit',
      targetLabel: 'notes.txt · PC-003',
      details: 'Laptop phòng Kế toán (Desktop)',
      createdAt: new Date(Date.now() - 7200000).toISOString(),
    },
    {
      id: 'demo-audit-3',
      actorId: 'demo-admin',
      actorName: 'Nguyễn Minh Quân',
      action: 'ProfileQuotaUpdated',
      resourceId: 'p1000003-demo-audit',
      targetLabel: 'khoa · Trần Đăng Khoa',
      details: 'Hạn mức: 10 → 15 file',
      createdAt: new Date(Date.now() - 86400000).toISOString(),
    },
    {
      id: 'demo-audit-4',
      actorId: 'demo-khoa',
      actorName: 'Trần Đăng Khoa',
      action: 'ServerFileDelete',
      resourceId: 'f2000004-demo-audit',
      targetLabel: 'nhap_cu.txt · PC-001',
      details: 'Máy trạm phòng Sản phẩm (RecycleBin)',
      createdAt: new Date(Date.now() - 172800000).toISOString(),
    },
  ];

  // Dữ liệu metadata file mẫu phục vụ trang FilesAdminPage ở chế độ demo.
  const seededAdminFiles: AdminFile[] = [
    {
      id: 'demo-file-1',
      profileId: 'p1',
      userId: 'demo-khoa',
      userName: 'Trần Đăng Khoa',
      assetId: 'pc-001',
      assetName: 'PC-001',
      folder: 'Desktop',
      name: 'bao_cao.docx',
      extension: '.docx',
      sizeBytes: 24576,
      storageBackend: 'Server',
    },
    {
      id: 'demo-file-2',
      profileId: 'p1',
      userId: 'demo-khoa',
      userName: 'Trần Đăng Khoa',
      assetId: 'pc-001',
      assetName: 'PC-001',
      folder: 'Documents',
      name: 'data.csv',
      extension: '.csv',
      sizeBytes: 1024,
      storageBackend: 'Server',
    },
    {
      id: 'demo-file-3',
      profileId: 'p2',
      userId: 'demo-an',
      userName: 'Nguyễn Hoài An',
      assetId: 'pc-003',
      assetName: 'PC-003',
      folder: 'Desktop',
      name: 'notes.txt',
      extension: '.txt',
      sizeBytes: 512,
      storageBackend: 'Server',
    },
  ];

  return {
    users,
    passwords,
    assets,
    specifications,
    approvalAttempts: new Map(),
    profiles,
    limits,
    fileHistory: new Map(),
    sessions: [],
    grants: new Set([
      'pc-001:demo-khoa',
      'pc-001:demo-an',
      'pc-002:demo-khoa',
      'pc-002:demo-an',
      'pc-003:demo-an',
    ]),
    assignments: [
      {
        id: demoUid(),
        assetId: 'pc-001',
        userId: 'demo-khoa',
        username: 'khoa',
        status: 'Active',
        assignedAt: now,
        assignedBy: 'admin',
        notes: 'Cấp phát cho nhóm Sản phẩm',
        returnedAt: null,
        closedBy: null,
        closeNotes: null,
      },
    ],
    tickets,
    ticketSequence: tickets.length,
    agents,
    replay: new Map(),
    auditLogs,
    seededAdminFiles,
    accountLimit,
    accountUsed,
    information,
    employeeInfo,
    snapshot,
  };
}
