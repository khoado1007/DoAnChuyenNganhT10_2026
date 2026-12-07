import { listAllUsers } from '../api/users';
import type { UserResponse } from '../types/user';
import { useAsyncData } from './useAsyncData';

/**
 * Tải toàn bộ danh sách tài khoản phục vụ bộ lọc quản trị và phân công kỹ thuật viên.
 * Hoạt động đồng nhất trên cả API thật lẫn chế độ demo (`?demo=1`).
 */
export function useAdminUsers() {
  const { data, loading, error, reload } = useAsyncData<UserResponse[]>(
    signal => listAllUsers(signal),
    [],
    { initialData: [], resetOnLoad: true },
  );

  return {
    users: data,
    loading,
    error: error ? `Không tải được danh sách bộ lọc: ${error}` : '',
    retry: reload,
  };
}
