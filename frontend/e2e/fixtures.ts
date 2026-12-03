import { test as base, type Page } from '@playwright/test'

type Role = 'STUDENT' | 'COORDINATOR' | 'ADMIN'

// Khớp src/features/auth/store.ts (STORAGE_KEY + AuthSession).
const STORAGE_KEY = 'fbus.auth.session'

/** Đăng nhập sẵn bằng cách ghi session vào localStorage trước khi trang tải. */
export async function loginAs(page: Page, role: Role) {
  const session = {
    accessToken: `e2e-${role.toLowerCase()}-token`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: {
      id: `e2e-${role}`,
      fullName: `E2E ${role}`,
      email: `${role.toLowerCase()}@e2e.test`,
      role,
    },
  }
  await page.addInitScript(([key, value]) => window.localStorage.setItem(key, value), [
    STORAGE_KEY,
    JSON.stringify(session),
  ] as const)
}

/** Trả envelope thành công `{ success, data, message }` cho một endpoint. */
export async function mockApi(page: Page, path: string, data: unknown, status = 200) {
  await page.route(`**/api/v1${path}*`, (route) =>
    route.fulfill({
      status,
      contentType: 'application/json',
      body: JSON.stringify(
        status < 400 ? { success: true, data, message: 'OK' } : { success: false, error: data },
      ),
    }),
  )
}

// Mặc định: mọi API chưa mock trả 404 ⇒ không test nào vô tình gọi backend thật.
export const test = base.extend({
  page: async ({ page }, provide) => {
    await page.route('**/api/v1/**', (route) =>
      route.fulfill({
        status: 404,
        contentType: 'application/json',
        body: JSON.stringify({
          success: false,
          error: { code: 'RESOURCE_NOT_FOUND', message: 'not mocked' },
        }),
      }),
    )
    // Trang chuyến Admin luôn gọi gợi ý đổi xe; mặc định rỗng để test không liên quan không gặp lỗi "chưa mock".
    // Đăng ký sau route 404 nên được ưu tiên; test cần dữ liệu riêng tự mock lại.
    await page.route('**/api/v1/admin/vehicle-suggestions*', (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, data: [], message: 'OK' }),
      }),
    )
    await provide(page)
  },
})

export { expect } from '@playwright/test'
