import createClient from 'openapi-fetch'
import type { paths } from './schema'

/**
 * Client gọi API duy nhất của frontend — kiểu dữ liệu lấy từ schema.d.ts (sinh bằng `npm run gen:api`).
 * Dev: Vite proxy chuyển /api tới backend (vite.config.ts). Khác origin: đặt VITE_API_BASE_URL.
 */
export const api = createClient<paths>({
  baseUrl: import.meta.env.VITE_API_BASE_URL ?? '',
})
