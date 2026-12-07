/** Trạng thái của một lượt cấp phát / bàn giao tài sản. */
export type AssignmentStatus = 'Active' | 'Returned' | 'Revoked';

/** Bản ghi lịch sử bàn giao tài sản cho nhân viên. */
export interface AssignmentResponse {
  id: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  userId: string;
  username: string;
  assignedAt: string;
  returnedAt: string | null;
  status: AssignmentStatus;
  assignedBy: string;
  notes: string;
  closedBy: string | null;
  closeNotes: string | null;
}

/** Yêu cầu cấp phát tài sản cho một nhân viên. */
export interface AssignAssetRequest {
  userId: string;
  notes: string;
}

/** Yêu cầu đóng lượt cấp phát khi trả hoặc thu hồi tài sản. */
export interface CloseAssignmentRequest {
  assignmentId?: string;
  notes: string;
}
