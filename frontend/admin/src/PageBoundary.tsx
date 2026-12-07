import { Component, Suspense, type ReactNode } from 'react';

interface PageBoundaryProps {
  children: ReactNode;
}

interface PageBoundaryState {
  failed: boolean;
}

/** Bao bọc các trang tải bất đồng bộ (`React.lazy`) và hiển thị nút tải lại khi phát sinh lỗi render. */
export default class PageBoundary extends Component<PageBoundaryProps, PageBoundaryState> {
  state: PageBoundaryState = { failed: false };

  /** Chuyển ranh giới lỗi sang trạng thái dự phòng khi cây con ném ngoại lệ render. */
  static getDerivedStateFromError(): PageBoundaryState {
    return { failed: true };
  }

  /** Hiển thị thông báo lỗi có `role="alert"` hoặc nội dung con trong `Suspense`. */
  render() {
    if (this.state.failed) {
      return (
        <div className="session-loading" role="alert">
          <p>Không tải được trang. Kiểm tra kết nối và tải lại.</p>
          <button onClick={() => window.location.reload()}>Tải lại trang</button>
        </div>
      );
    }
    return (
      <Suspense fallback={<div className="session-loading" role="status">Đang tải trang…</div>}>
        {this.props.children}
      </Suspense>
    );
  }
}
