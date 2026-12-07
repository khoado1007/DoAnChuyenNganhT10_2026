import { Button, Input, Modal, Typography } from 'antd';
import type { AgentTokenResponse } from '../types/agent';

/** Props cho modal hiển thị token đăng ký / phục hồi dùng một lần. */
export interface AgentTokenModalProps {
  token: AgentTokenResponse | null;
  onClose: () => void;
}

/** Modal hiển thị token Agent đúng một lần kèm hướng dẫn chạy lệnh `enroll` / `re-enroll`. */
export default function AgentTokenModal({ token, onClose }: AgentTokenModalProps) {
  return (
    <Modal
      title="Token đăng ký — chỉ hiển thị lần này"
      open={token !== null}
      onCancel={onClose}
      footer={<Button onClick={onClose}>Đã lưu, đóng</Button>}
      destroyOnHidden
    >
      {token && (
        <>
          <Typography.Paragraph>
            Nhập token vào lời nhắc đăng ký của Python Agent. Không gửi token qua chat hay lưu vào
            source code.
          </Typography.Paragraph>
          <Input.TextArea aria-label="Token đăng ký" readOnly value={token.token} autoSize />
          <Typography.Paragraph style={{ marginTop: 8 }}>
            Hướng dẫn phục hồi: Nếu máy đã có file state cũ, chạy:
            <pre
              style={{
                background: '#f5f5f5',
                padding: '6px 8px',
                borderRadius: 4,
                marginTop: 4,
                overflowX: 'auto',
              }}
            >
              python itam_agent.py re-enroll --server ... --mode ... --state ...
            </pre>
            hoặc chạy lệnh <code>enroll</code> nếu khởi tạo trên máy mới/state sạch.
          </Typography.Paragraph>
          <Typography.Paragraph type="secondary">
            Hết hạn: {new Date(token.expiresAt).toLocaleString('vi-VN')}
          </Typography.Paragraph>
        </>
      )}
    </Modal>
  );
}
