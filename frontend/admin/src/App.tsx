import { lazy, useEffect } from 'react';
import { Alert, Button, Result, Spin } from 'antd';
import { useAuthSession } from './hooks/useAuthSession';
import { usePathname } from './hooks/usePathname';
import LoginPage from './pages/LoginPage';
import {
  anonymousLandingPath,
  destinationAfterLogin,
  homeForRole,
  isAdminPath,
  isMachinePath,
  resolveRoute,
} from './routing';

const AdminPreviewPage = lazy(() => import('./pages/AdminPreviewPage'));
const MachinesPage = lazy(() => import('./pages/MachinesPage'));
const PortalPage = lazy(() => import('./pages/PortalPage'));

/** Thành phần gốc điều phối phiên đăng nhập, phân quyền theo vai trò và trang hiện tại. */
export default function App() {
  const { path, navigate } = usePathname();
  const { user, setUser, checking, error, sessionVersion, logout, retry } = useAuthSession(
    path,
    navigate,
  );

  // Chuyển hướng đường dẫn gốc `/` về trang mặc định `/employee`.
  useEffect(() => {
    if (path === '/') {
      navigate(anonymousLandingPath, true);
    }
  }, [path, navigate]);

  // Đưa người đã đăng nhập ở `/login` về trang chủ tương ứng với vai trò.
  useEffect(() => {
    if (user && ['/login', '/login/'].includes(path)) {
      navigate(homeForRole(user.role), true);
    }
  }, [user, path, navigate]);

  if (isMachinePath(path)) {
    return (
      <MachinesPage
        key={sessionVersion}
        path={path}
        navigate={navigate}
        user={user}
        onUserChange={setUser}
      />
    );
  }

  if (checking) {
    return (
      <div className="session-loading">
        <Spin size="large" />
        <p>Đang kiểm tra phiên đăng nhập…</p>
      </div>
    );
  }

  if (error) {
    return (
      <div className="session-loading">
        <Alert type="error" showIcon message={error} />
        <Button onClick={retry}>Thử lại</Button>
        <Button type="text" onClick={() => void logout(true)}>
          Về đăng nhập
        </Button>
      </div>
    );
  }

  if (!user) {
    return (
      <LoginPage
        isAdminRoute={isAdminPath(path)}
        onNavigate={navigate}
        onLogin={value => {
          setUser(value);
          navigate(destinationAfterLogin(path, value.role), true);
        }}
      />
    );
  }

  const effectivePath = ['/', '/login', '/login/'].includes(path) ? homeForRole(user.role) : path;
  const route = resolveRoute(effectivePath, user.role);

  if (route.kind === 'forbidden' || route.kind === 'not-found') {
    const isForbidden = route.kind === 'forbidden';
    return (
      <Result
        status={isForbidden ? '403' : '404'}
        title={
          isForbidden ? 'Bạn không có quyền truy cập khu vực này' : 'Không tìm thấy trang'
        }
        extra={
          <>
            <Button onClick={() => navigate(homeForRole(user.role), true)}>Về trang của tôi</Button>
            <Button onClick={() => void logout()}>Đăng xuất</Button>
          </>
        }
      />
    );
  }

  if (route.kind === 'admin') {
    return (
      <AdminPreviewPage
        user={user}
        onLogout={() => void logout()}
        onOpenMachines={() => navigate('/employee')}
        section={route.section}
        setSection={section => navigate(section === 'overview' ? '/admin' : `/admin/${section}`)}
      />
    );
  }

  return <PortalPage user={user} onLogout={() => void logout()} navigate={navigate} />;
}
