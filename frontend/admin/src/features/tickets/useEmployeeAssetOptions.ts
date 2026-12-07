import { useEffect, useState } from 'react';
import { getMyAssets } from '../../api/assets';
import { listMachines } from '../../api/machines';
import type { AssignmentResponse } from '../../types/assignment';
import type { Machine } from '../../types/machine';

/** Tùy chọn thiết bị liên quan hiển thị khi nhân viên gửi yêu cầu hỗ trợ. */
export interface AssetSelectOption {
  value: string;
  label: string;
}

/**
 * Tải gộp danh sách máy khả dụng và tài sản được bàn giao cho nhân viên hiện tại,
 * loại bỏ trùng lặp theo mã tài sản (`id` / `assetId`).
 */
export function useEmployeeAssetOptions(): AssetSelectOption[] {
  const [options, setOptions] = useState<AssetSelectOption[]>([]);

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([
      listMachines(controller.signal).catch(() => [] as Machine[]),
      getMyAssets(controller.signal).catch(() => [] as AssignmentResponse[]),
    ]).then(([machines, mine]) => {
      if (controller.signal.aborted) return;
      const map = new Map<string, string>();
      for (const machine of machines) {
        map.set(machine.id, `${machine.assetCode} · ${machine.name}`);
      }
      for (const item of mine) {
        if (item.assetId && !map.has(item.assetId)) {
          map.set(item.assetId, `${item.assetCode ?? ''} · ${item.assetName ?? 'Thiết bị được giao'}`);
        }
      }
      setOptions([...map.entries()].map(([value, label]) => ({ value, label })));
    });
    return () => controller.abort();
  }, []);

  return options;
}
