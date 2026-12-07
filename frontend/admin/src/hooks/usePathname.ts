import { useCallback, useEffect, useState } from 'react';

/** Hàm điều hướng lịch sử trình duyệt đồng bộ với state React. */
export type NavigateFn = (next: string, replace?: boolean) => void;

/**
 * Hook quản lý `window.location.pathname` thông qua History API (`pushState` / `replaceState`)
 * và tự động đồng bộ khi người dùng bấm nút Quay lại / Tiến tới (`popstate`).
 */
export function usePathname(): { path: string; navigate: NavigateFn } {
  const [path, setPath] = useState(window.location.pathname);

  const navigate = useCallback<NavigateFn>((next, replace = false) => {
    if (replace) {
      window.history.replaceState(null, '', next);
    } else {
      window.history.pushState(null, '', next);
    }
    setPath(next);
  }, []);

  useEffect(() => {
    const handlePopState = () => setPath(window.location.pathname);
    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, []);

  return { path, navigate };
}
