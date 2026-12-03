/**
 * Bảng ánh xạ mã lỗi nghiệp vụ từ `docs/05-API-SPEC.md` §1.2 sang câu tiếng Việt.
 * Luôn hiển thị câu tiếng Việt theo `error.code`, không hiển thị `error.message` thô từ server.
 */
export const ERROR_MESSAGES: Record<string, string> = {
  VALIDATION_ERROR: 'Thông tin nhập vào chưa hợp lệ. Vui lòng kiểm tra lại.',
  UNAUTHORIZED: 'Phiên đăng nhập đã hết hạn hoặc không hợp lệ. Vui lòng đăng nhập lại.',
  FORBIDDEN_ROLE: 'Bạn không có quyền truy cập hoặc thực hiện thao tác này.',
  BOOKING_BANNED: 'Tài khoản của bạn đang bị tạm khóa quyền đặt chỗ do vắng mặt nhiều lần.',
  RESOURCE_NOT_FOUND: 'Không tìm thấy dữ liệu yêu cầu.',
  TRIP_FULL: 'Chuyến xe đã hết chỗ trống.',
  TARGET_TRIP_FULL: 'Chuyến xe bạn muốn đổi sang đã hết chỗ trống.',
  VEHICLE_CONFLICT:
    'Xe này đã được phân công cho một chuyến khác trong cùng ngày, ca và chiều di chuyển.',
  SLOT_CONFLICT: 'Bạn đã có một vé khác trong cùng khung giờ và chiều di chuyển.',
  INVALID_STATE_TRANSITION: 'Trạng thái hiện tại không cho phép thực hiện thao tác này.',
  BOOKING_WINDOW_CLOSED:
    'Chuyến đã đóng đăng ký (chốt danh sách trước 12 giờ) hoặc vượt quá giới hạn đặt trước 30 ngày.',
  CANCELLATION_WINDOW_CLOSED:
    'Đã qua mốc chốt danh sách (12 giờ trước giờ chạy), không thể hủy vé.',
  SERVICE_UNAVAILABLE:
    'Dịch vụ tính đường tạm thời không khả dụng hoặc chưa được cấu hình. Vui lòng thử lại sau.',
  INTERNAL_ERROR: 'Hệ thống đang gặp sự cố tạm thời. Vui lòng thử lại sau ít phút.',
  NETWORK_ERROR: 'Không thể kết nối tới máy chủ. Vui lòng kiểm tra kết nối mạng và thử lại.',
}

const DEFAULT_ERROR_MESSAGE = 'Đã có lỗi xảy ra. Vui lòng thử lại sau.'

export class ApiError extends Error {
  readonly code: string
  readonly status: number
  readonly details?: Record<string, unknown>

  constructor(code: string, status: number, details?: Record<string, unknown>) {
    super(getErrorMessage(code))
    this.name = 'ApiError'
    this.code = code
    this.status = status
    this.details = details
  }
}

interface ErrorEnvelopeShape {
  error?: {
    code?: unknown
    details?: unknown
  }
}

export function extractApiError(errorBody: unknown, status: number): ApiError {
  if (typeof errorBody === 'object' && errorBody !== null && 'error' in errorBody) {
    const envelope = errorBody as ErrorEnvelopeShape
    const code = typeof envelope.error?.code === 'string' ? envelope.error.code : undefined
    const details =
      typeof envelope.error?.details === 'object' && envelope.error.details !== null
        ? (envelope.error.details as Record<string, unknown>)
        : undefined
    if (code) {
      return new ApiError(code, status, details)
    }
  }

  if (status === 401) return new ApiError('UNAUTHORIZED', status)
  if (status === 403) return new ApiError('FORBIDDEN_ROLE', status)
  if (status === 404) return new ApiError('RESOURCE_NOT_FOUND', status)
  if (status === 400) return new ApiError('VALIDATION_ERROR', status)
  if (status === 0) return new ApiError('NETWORK_ERROR', status)
  return new ApiError('INTERNAL_ERROR', status)
}

export function getErrorMessage(errorOrCode: unknown): string {
  if (typeof errorOrCode === 'string') {
    return ERROR_MESSAGES[errorOrCode] ?? DEFAULT_ERROR_MESSAGE
  }
  if (errorOrCode instanceof ApiError) {
    return ERROR_MESSAGES[errorOrCode.code] ?? DEFAULT_ERROR_MESSAGE
  }
  if (errorOrCode instanceof TypeError) {
    return ERROR_MESSAGES.NETWORK_ERROR
  }
  return DEFAULT_ERROR_MESSAGE
}
