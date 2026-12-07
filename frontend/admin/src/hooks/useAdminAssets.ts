import { listAssets } from '../api/assets';
import type { AssetResponse } from '../types/asset';
import { useAsyncData } from './useAsyncData';

/** Tải danh mục tài sản phục vụ dropdown lọc theo máy trong các trang quản trị. */
export function useAdminAssets() {
  const { data, loading, error, reload } = useAsyncData<AssetResponse[]>(
    signal => listAssets(signal),
    [],
    { initialData: [], resetOnLoad: true },
  );

  return {
    assets: data,
    loading,
    error: error ? `Không tải được danh sách bộ lọc: ${error}` : '',
    retry: reload,
  };
}
