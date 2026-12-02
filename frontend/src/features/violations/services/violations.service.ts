import { api, unwrapApiResponse } from '@/api/client'
import type { StudentSearchItem, StudentViolations, UnbanResult } from '../types'

export const violationsService = {
  async searchStudents(search: string): Promise<StudentSearchItem[]> {
    const result = await api.GET('/api/v1/admin/students', { params: { query: { search } } })
    return unwrapApiResponse<StudentSearchItem[]>(result)
  },

  async getViolations(studentId: string): Promise<StudentViolations> {
    const result = await api.GET('/api/v1/admin/students/{studentId}/violations', {
      params: { path: { studentId } },
    })
    return unwrapApiResponse<StudentViolations>(result)
  },

  async unban(studentId: string, reason: string): Promise<UnbanResult> {
    const result = await api.POST('/api/v1/admin/students/{studentId}/unban', {
      params: { path: { studentId } },
      body: { reason },
    })
    return unwrapApiResponse<UnbanResult>(result)
  },
}
