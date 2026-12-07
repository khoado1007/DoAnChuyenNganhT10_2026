import { handleAdmin } from './handlers/admin';
import { handleAuthenticatedAuth, handlePublicAuth } from './handlers/auth';
import { handleAuthenticatedMachines, handlePublicMachines } from './handlers/machines';
import { handleTickets } from './handlers/tickets';
import { fail, safeJsonBody, type DemoRequestContext } from './http';
import { createDemoState } from './state';

/**
 * Tạo adapter `fetch` giả lập hoàn toàn trong bộ nhớ phục vụ chế độ xem trước UI (`?demo=1`).
 * Không gọi backend hay Agent; toàn bộ dữ liệu được đặt lại khi tải lại trang.
 */
export function createDemoFetch(): typeof fetch {
  const state = createDemoState();

  return async (input, init = {}) => {
    if (init.signal?.aborted) {
      throw new DOMException('Request aborted', 'AbortError');
    }

    const url = new URL(String(input), 'http://demo.local');
    const path = url.pathname.replace(/^\/api/, '');
    const method = init.method ?? 'GET';
    const headers = new Headers(init.headers);
    const token = headers.get('Authorization')?.replace('Bearer preview:', '');
    const actor = state.users.find(user => user.id === token && user.status === 'Active');

    const parsedBody = safeJsonBody(init.body);
    if (!parsedBody.ok) {
      return fail('Dữ liệu yêu cầu không hợp lệ.', 400);
    }

    const ctx: DemoRequestContext = {
      url,
      path,
      method,
      headers,
      body: parsedBody.value,
      actor,
    };

    const publicResponse = handlePublicAuth(state, ctx) ?? handlePublicMachines(state, ctx);
    if (publicResponse) return publicResponse;

    if (path === '/not-implemented') {
      return fail('Chức năng chưa có trong demo.', 404);
    }
    if (!actor) {
      return fail('Vui lòng đăng nhập tài khoản demo.', 401);
    }

    return (
      handleAuthenticatedAuth(state, ctx) ??
      handleAuthenticatedMachines(state, ctx) ??
      handleTickets(state, ctx) ??
      handleAdmin(state, ctx) ??
      fail('Chức năng chưa có trong bản xem trước giao diện.', 404)
    );
  };
}
