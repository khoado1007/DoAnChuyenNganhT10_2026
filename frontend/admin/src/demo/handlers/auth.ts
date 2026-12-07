import { fail, ok, type DemoRequestContext } from '../http';
import type { DemoState } from '../state';

/** Xử lý đăng nhập công khai trong chế độ demo. */
export function handlePublicAuth(state: DemoState, ctx: DemoRequestContext): Response | null {
  if (ctx.path !== '/auth/login') return null;
  const username = String(ctx.body.username ?? '')
    .trim()
    .replace(/^COMPANY\\/i, '')
    .toLowerCase();
  const user = state.users.find(
    item => item.username.toLowerCase() === username && item.status === 'Active',
  );
  if (!user || ctx.body.password !== state.passwords.get(user.id)) {
    return fail('Sai tài khoản demo hoặc mật khẩu. Dùng Demo@12345.', 401);
  }
  return ok({ accessToken: `preview:${user.id}`, user });
}

/** Xử lý các endpoint hồ sơ cá nhân và tài sản được giao sau khi đã xác thực. */
export function handleAuthenticatedAuth(state: DemoState, ctx: DemoRequestContext): Response | null {
  const actor = ctx.actor!;
  if (ctx.path === '/auth/me') {
    return ok(actor);
  }
  if (ctx.path === '/me/assets') {
    const mine = state.assignments
      .filter(item => item.userId === actor.id && item.status === 'Active')
      .map(item => {
        const asset = state.assets.find(candidate => candidate.id === item.assetId);
        return { ...item, assetName: asset?.name, assetCode: asset?.assetCode };
      });
    return ok(mine);
  }
  return null;
}
