import { expect, loginAs, mockApi, test } from './fixtures'

test('chưa đăng nhập vào trang cần quyền ⇒ chuyển về /login', async ({ page }) => {
  await page.goto('/my-tickets')
  await expect(page).toHaveURL(/\/login/)
  await expect(page.getByRole('heading', { name: 'F-BUS' })).toBeVisible()
})

test('dev login bằng tài khoản sinh viên ⇒ vào trang tra cứu chuyến', async ({ page }) => {
  await mockApi(page, '/auth/dev-login', {
    accessToken: 'e2e-token',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: {
      id: 'u1',
      fullName: 'Sinh viên mẫu',
      email: 'student.demo@fpt.edu.vn',
      role: 'STUDENT',
    },
  })

  await page.goto('/login')
  await page.getByRole('button', { name: /Đăng nhập nhanh/ }).click()
  await page.getByRole('button', { name: 'Vào bằng tài khoản mẫu' }).click()

  await expect(page).toHaveURL(/\/trips$/)
})

test('sinh viên vào trang admin ⇒ thấy trang 403', async ({ page }) => {
  await loginAs(page, 'STUDENT')
  await page.goto('/admin/stops')
  await expect(page.getByText('403 · FORBIDDEN_ROLE')).toBeVisible()
})

test('mỗi role về đúng trang chủ của mình', async ({ page }) => {
  await loginAs(page, 'ADMIN')
  await page.goto('/')
  await expect(page).toHaveURL(/\/admin\/stops$/)
})
