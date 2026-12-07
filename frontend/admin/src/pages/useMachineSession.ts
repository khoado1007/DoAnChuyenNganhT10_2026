import { useEffect, useRef, useState } from 'react';
import { clearSession, deviceSessions, getToken } from '../api/auth';
import { ApiError } from '../api/client';
import {
  endMachineSession,
  executeProfileOperation,
  getProfileSnapshot,
  reportMachinePage,
  startMachineSession,
} from '../api/machines';
import type { NavigateFn } from '../hooks/usePathname';
import type { UserResponse } from '../types/auth';
import type { DeviceSession, MachineProfile } from '../types/machine';
import { getErrorMessage } from '../utils/errors';

/**
 * Hook quản lý vòng đời phiên đăng nhập trên một máy công ty cụ thể:
 * khôi phục phiên khi tải lại trang, mở phiên mới kèm `ensure` Desktop,
 * dọn phiên nếu khởi tạo thất bại và đăng xuất an toàn.
 */
export function useMachineSession(
  device: string,
  navigate: NavigateFn,
  onUserChange: (user: UserResponse | null) => void,
) {
  const [profile, setProfile] = useState<MachineProfile | null>(null);
  const [restoring, setRestoring] = useState(true);
  const [restoreError, setRestoreError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const [error, setError] = useState('');
  const [leaving, setLeaving] = useState(false);
  const [passwordChanged, setPasswordChanged] = useState(false);
  const active = useRef<AbortController | null>(null);
  const loginPath = `/machines/${device}/login`;
  const desktopPath = `/machines/${device}/desktop`;

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    active.current = controller;
    setProfile(null);
    setRestoring(true);
    setRestoreError('');
    setError('');
    setLeaving(false);
    setPasswordChanged(false);

    async function restore() {
      const saved = getToken() ? deviceSessions.read(device || undefined) : null;
      if (!device && saved) {
        navigate(`/machines/${saved.deviceId}/desktop`, true);
        return;
      }
      if (!saved) {
        if (device && window.location.pathname === desktopPath) {
          navigate(loginPath, true);
        }
        setRestoring(false);
        return;
      }

      try {
        // Báo tín hiệu `leaving = false` trước để hủy bỏ hiệu lực beacon `pagehide` trước đó.
        await reportMachinePage(false);
        const snapshot = await getProfileSnapshot(device, saved.sessionId, signal);
        if (signal.aborted) return;
        if (snapshot.deviceId !== device || snapshot.sessionId !== saved.sessionId) {
          throw new Error('Máy chủ trả về phiên không khớp với máy đã chọn.');
        }
        setProfile(snapshot);
        if (window.location.pathname !== desktopPath) {
          navigate(desktopPath, true);
        }
      } catch (cause) {
        if (signal.aborted) return;
        if (cause instanceof ApiError && [400, 401, 403, 404, 423].includes(cause.status)) {
          clearSession();
          onUserChange(null);
          navigate(loginPath, true);
          setError(
            cause.status === 423
              ? cause.message
              : 'Phiên đã hết hạn hoặc quyền sử dụng máy đã thay đổi. Vui lòng đăng nhập lại.',
          );
        } else {
          setRestoreError('Chưa thể kiểm tra phiên trên máy. Kiểm tra kết nối và thử lại.');
        }
      } finally {
        if (!signal.aborted) {
          setRestoring(false);
        }
      }
    }

    void restore();
    return () => controller.abort();
  }, [device, loginPath, desktopPath, attempt, navigate, onUserChange]);

  function returnToLogin(message = '') {
    setProfile(null);
    setLeaving(false);
    setError(message);
    clearSession();
    onUserChange(null);
    navigate(loginPath, true);
  }

  async function enter(user: UserResponse) {
    const signal = active.current?.signal;
    if (!signal || signal.aborted) return;
    setPasswordChanged(false);
    setError('');
    let started: DeviceSession | undefined;
    try {
      started = await startMachineSession(device, signal);
      if (signal.aborted) return;
      deviceSessions.save(started);
      const snapshot = await executeProfileOperation(
        device,
        started.sessionId,
        { kind: 'ensure', folder: 'Desktop' },
        signal,
      );
      if (signal.aborted) return;
      setProfile(snapshot);
      onUserChange(user);
      navigate(desktopPath, true);
    } catch (cause) {
      if (signal.aborted) return;
      // Nếu mở phiên thành công nhưng `ensure` lỗi, cố gắng đóng phiên để tránh khóa máy với người khác.
      try {
        if (started) await endMachineSession(started);
        if (!signal.aborted) clearSession();
      } catch (cleanup) {
        if (!signal.aborted) {
          setRestoreError(
            `Chưa thể đóng phiên vừa tạo. Hãy thử khôi phục phiên. ${getErrorMessage(cleanup)}`,
          );
        }
      }
      if (!signal.aborted) {
        onUserChange(null);
        setError(getErrorMessage(cause, 'Không thể mở phiên trên máy.'));
      }
    }
  }

  async function leave() {
    const signal = active.current?.signal;
    if (!profile || !signal || signal.aborted || leaving) return;
    setLeaving(true);
    setError('');
    try {
      await endMachineSession(profile);
      if (!signal.aborted) returnToLogin();
    } catch (cause) {
      if (signal.aborted) return;
      if (cause instanceof ApiError && [401, 403, 423].includes(cause.status)) {
        returnToLogin();
      } else {
        setError(getErrorMessage(cause, 'Chưa thể đăng xuất máy.'));
        setLeaving(false);
      }
    }
  }

  function afterPasswordChange() {
    returnToLogin();
    setPasswordChanged(true);
  }

  return {
    profile: profile?.deviceId === device ? profile : null,
    error,
    restoring,
    restoreError,
    leaving,
    passwordChanged,
    enter,
    leave,
    returnToLogin,
    afterPasswordChange,
    retry: () => setAttempt(value => value + 1),
  };
}
