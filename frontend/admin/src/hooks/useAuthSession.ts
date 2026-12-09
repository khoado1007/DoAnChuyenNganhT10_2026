import { useCallback, useEffect, useState } from 'react';
import { clearSession, deviceSessions, getCurrentUser, getToken, sessionExpiredEvent } from '../api/auth';
import { ApiError } from '../api/client';
import { endMachineSession, reportMachinePage } from '../api/machines';
import { previewUserEvent } from '../demo/DemoBanner';
import { anonymousLandingPath, isAdminPath, isMachinePath, parseMachineDeviceId } from '../routing';
import type { UserResponse } from '../types/auth';
import type { NavigateFn } from './usePathname';

/**
 * Điều phối toàn bộ vòng đời phiên xác thực ở tầng ứng dụng:
 * - Khôi phục hồ sơ từ token trong `sessionStorage` và cho phép thử lại khi lỗi mạng.
 * - Xử lý sự kiện hết phiên (HTTP 401) và chuyển nhanh người dùng ở chế độ demo.
 * - Gửi beacon `pagehide`/`pageshow` theo số thứ tự `itdesk.machinePageSequence` cho phiên máy.
 * - Đóng phiên máy trước khi đăng xuất cục bộ và đưa về đúng cổng đăng nhập theo URL.
 */
export function useAuthSession(path: string, navigate: NavigateFn) {
  const [user, setUser] = useState<UserResponse | null>(null);
  const [checking, setChecking] = useState(Boolean(getToken()));
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const [sessionVersion, setSessionVersion] = useState(0);

  // Đồng bộ hồ sơ người dùng khi người dùng bấm chuyển nhanh trên thanh DemoBanner.
  useEffect(() => {
    const handlePreviewUser = (event: Event) => {
      setUser((event as CustomEvent<UserResponse | null>).detail);
      setError('');
      setChecking(false);
    };
    window.addEventListener(previewUserEvent, handlePreviewUser);
    return () => window.removeEventListener(previewUserEvent, handlePreviewUser);
  }, []);

  // Bảo vệ vòng đời phiên máy khi rời trang (`pagehide`) hoặc quay lại từ bfcache (`pageshow`).
  useEffect(() => {
    const leavePage = () => {
      void reportMachinePage(true).catch(() => {});
    };
    const returnToPage = (event: PageTransitionEvent) => {
      if (event.persisted && deviceSessions.read()) {
        window.location.reload();
      }
    };
    window.addEventListener('pagehide', leavePage);
    window.addEventListener('pageshow', returnToPage);
    return () => {
      window.removeEventListener('pagehide', leavePage);
      window.removeEventListener('pageshow', returnToPage);
    };
  }, []);

  // Khôi phục phiên đăng nhập hiện có và lắng nghe tín hiệu HTTP 401 toàn cục.
  useEffect(() => {
    const controller = new AbortController();

    const handleExpired = () => {
      setSessionVersion(value => value + 1);
      setUser(null);
      setError('');
      const currentPath = window.location.pathname;
      const deviceId = parseMachineDeviceId(currentPath);
      const target = deviceId
        ? `/machines/${deviceId}/login`
        : isAdminPath(currentPath)
          ? '/admin'
          : anonymousLandingPath;
      navigate(target, true);
    };

    window.addEventListener(sessionExpiredEvent, handleExpired);

    async function restoreSession() {
      const restoringToken = getToken();
      if (!restoringToken) {
        setChecking(false);
        return;
      }
      setChecking(true);
      setError('');
      try {
        const saved = deviceSessions.read();
        // Nếu đang ở trang ngoài `/machines/*` nhưng vẫn còn phiên máy, báo server là tab đang hoạt động.
        if (saved && !isMachinePath(window.location.pathname)) {
          try {
            await reportMachinePage(false);
          } catch (cause) {
            if (cause instanceof ApiError && [403, 423].includes(cause.status)) {
              clearSession();
              setUser(null);
              navigate(`/machines/${saved.deviceId}/login`, true);
              return;
            }
            throw cause;
          }
        }
        const restored = await getCurrentUser(controller.signal);
        // Bỏ qua kết quả cũ nếu token đã thay đổi trong lúc chờ phản hồi.
        if (!controller.signal.aborted && getToken() === restoringToken) {
          setUser(restored);
        }
      } catch (cause) {
        if (controller.signal.aborted) return;
        if (cause instanceof ApiError && cause.status === 401) {
          setUser(null);
        } else {
          setError('Chưa thể kiểm tra phiên đăng nhập. Kiểm tra kết nối máy chủ và thử lại.');
        }
      } finally {
        if (!controller.signal.aborted) {
          setChecking(false);
        }
      }
    }

    void restoreSession();
    return () => {
      controller.abort();
      window.removeEventListener(sessionExpiredEvent, handleExpired);
    };
  }, [attempt, navigate]);

  // Giữ đúng cổng đăng nhập theo URL hiện tại sau khi kết thúc phiên.
  // Khi máy chủ không phản hồi (status 0 / 408) hoặc người dùng buộc thoát từ màn hình lỗi, vẫn dọn phiên cục bộ để không bị kẹt.
  const logout = useCallback(
    async (forceLocal = false) => {
      const saved = deviceSessions.read();
      if (saved && getToken()) {
        try {
          await endMachineSession(saved);
        } catch (cause) {
          const ignorable =
            forceLocal ||
            !(cause instanceof ApiError) ||
            [0, 401, 403, 408, 423].includes(cause.status);
          if (!ignorable) {
            setError('Chưa thể đăng xuất máy. Vui lòng thử lại.');
            return;
          }
        }
      }
      clearSession();
      setUser(null);
      setError('');
      const target = saved
        ? `/machines/${saved.deviceId}/login`
        : isAdminPath(path)
          ? '/admin'
          : anonymousLandingPath;
      navigate(target, true);
    },
    [navigate, path],
  );

  const retry = useCallback(() => {
    setAttempt(value => value + 1);
  }, []);

  return {
    user,
    setUser,
    checking,
    error,
    sessionVersion,
    logout,
    retry,
  };
}
