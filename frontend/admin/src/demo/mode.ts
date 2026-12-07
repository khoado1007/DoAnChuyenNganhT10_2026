const PREVIEW_MODE_KEY = 'itdesk.previewMode';
const isBrowser = typeof window !== 'undefined';

if (isBrowser) {
  const option = new URLSearchParams(window.location.search).get('demo');
  if (option === '1') sessionStorage.setItem(PREVIEW_MODE_KEY, '1');
  if (option === '0') sessionStorage.removeItem(PREVIEW_MODE_KEY);
}

/** Cờ xác định tab hiện tại đang chạy ở chế độ xem trước dữ liệu trong bộ nhớ (`?demo=1`). */
export const isDemoMode = isBrowser && sessionStorage.getItem(PREVIEW_MODE_KEY) === '1';
