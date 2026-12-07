import { useEffect, useState } from 'react';
import { Alert, Button, Modal, Space } from 'antd';
import { getPasswordPolicy, skipPasswordReminder } from '../api/auth';
import { isDemoMode } from '../demo/mode';
import type { PasswordPolicy } from '../types/auth';
import { getErrorMessage } from '../utils/errors';

/** Props cho hộp thoại kiểm tra định kỳ và nhắc đổi mật khẩu theo chu kỳ 7 ngày. */
export interface PasswordReminderProps {
  /** Tạm ẩn modal nhắc khi người dùng đang mở modal tài khoản hoặc đang có thao tác file bận. */
  editing: boolean;
  onChange: () => void;
}

/** Kiểm tra chính sách mật khẩu định kỳ (60 giây / khi focus tab) và nhắc nhân viên đổi mật khẩu. */
export default function PasswordReminder({ editing, onChange }: PasswordReminderProps) {
  const [policy, setPolicy] = useState<PasswordPolicy | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (isDemoMode) return;
    const controller = new AbortController();
    // Tránh gửi chồng nhiều request kiểm tra khi sự kiện `focus` và `setInterval` trùng nhau.
    let fetching = false;

    const load = async () => {
      if (fetching) return;
      fetching = true;
      try {
        const value = await getPasswordPolicy(controller.signal);
        if (!controller.signal.aborted) {
          setPolicy(value);
          setError('');
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(cause, 'Chưa kiểm tra được hạn đổi mật khẩu.'));
        }
      } finally {
        fetching = false;
      }
    };

    void load();
    const timer = window.setInterval(() => void load(), 60000);
    const handleFocus = () => void load();
    window.addEventListener('focus', handleFocus);
    return () => {
      controller.abort();
      window.clearInterval(timer);
      window.removeEventListener('focus', handleFocus);
    };
  }, [attempt]);

  async function skip() {
    if (!policy?.reminderDay || busy) return;
    setBusy(true);
    setError('');
    try {
      await skipPasswordReminder(policy.reminderDay);
      setPolicy(null);
      setAttempt(value => value + 1);
    } catch (cause) {
      setError(getErrorMessage(cause, 'Không thể bỏ qua lời nhắc lúc này.'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      {error && !policy?.reminderDay && (
        <Alert
          type="warning"
          message="Chưa kiểm tra được hạn đổi mật khẩu"
          action={<Button onClick={() => setAttempt(value => value + 1)}>Thử lại</Button>}
        />
      )}
      <Modal
        title="Nhắc đổi mật khẩu"
        open={Boolean(policy?.reminderDay) && !editing}
        closable={false}
        maskClosable={false}
        keyboard={false}
        footer={
          <Space>
            <Button disabled={busy} onClick={onChange}>
              Đổi ngay
            </Button>
            <Button loading={busy} onClick={() => void skip()}>
              Bỏ qua lần này
            </Button>
          </Space>
        }
      >
        <p>
          {policy?.reminderDay === 1
            ? 'Tài khoản mới được cấp hoặc đặt lại mật khẩu.'
            : `Đã đến ngày ${policy?.reminderDay} của chu kỳ đổi mật khẩu.`}
        </p>
        <p>
          Hãy đổi mật khẩu trước{' '}
          <strong>
            {policy?.deadline
              ? new Date(policy.deadline).toLocaleString('vi-VN')
              : 'hạn được thông báo'}
          </strong>
          . Hết hạn 7 ngày, tài khoản sẽ bị khóa; cần Admin mở lại.
        </p>
        <p>Bỏ qua không gia hạn. Hệ thống nhắc lại ở ngày 5, 6 và 7 nếu bạn chưa đổi.</p>
        {error && <Alert type="error" showIcon message={error} />}
      </Modal>
    </>
  );
}
