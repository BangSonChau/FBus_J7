import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { violationsService } from '../services/violations.service'

export const VIOLATION_QUERY_KEYS = {
  students: ['admin', 'students'] as const,
  violations: (studentId: string) => ['admin', 'violations', studentId] as const,
}

export function useStudentSearch(term: string | null) {
  return useQuery({
    queryKey: [...VIOLATION_QUERY_KEYS.students, term],
    queryFn: () => violationsService.searchStudents(term!),
    enabled: term !== null,
  })
}

export function useStudentViolations(studentId: string | null) {
  return useQuery({
    queryKey: VIOLATION_QUERY_KEYS.violations(studentId ?? ''),
    queryFn: () => violationsService.getViolations(studentId!),
    enabled: studentId !== null,
  })
}

export function useUnbanStudent() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ studentId, reason }: { studentId: string; reason: string }) =>
      violationsService.unban(studentId, reason),
    onSuccess: async (_result, { studentId }) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: VIOLATION_QUERY_KEYS.violations(studentId) }),
        queryClient.invalidateQueries({ queryKey: VIOLATION_QUERY_KEYS.students }),
      ])
    },
  })
}
