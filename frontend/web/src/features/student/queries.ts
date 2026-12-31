import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  getStudentGrades,
  getStudentLessonEvents,
  getStudentWeeklySchedule,
  submitStudentJustification,
} from './api'
import type { SubmitJustificationRequest } from './types'

export const studentQueryKeys = {
  all: ['student'] as const,
  schedule: () => [...studentQueryKeys.all, 'schedule'] as const,
  grades: () => [...studentQueryKeys.all, 'grades'] as const,
  events: () => [...studentQueryKeys.all, 'events'] as const,
}

export function useStudentWeeklySchedule() {
  return useQuery({
    queryKey: studentQueryKeys.schedule(),
    queryFn: getStudentWeeklySchedule,
  })
}

export function useStudentGrades() {
  return useQuery({
    queryKey: studentQueryKeys.grades(),
    queryFn: getStudentGrades,
  })
}

export function useStudentLessonEvents() {
  return useQuery({
    queryKey: studentQueryKeys.events(),
    queryFn: getStudentLessonEvents,
  })
}

export function useSubmitStudentJustification() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: SubmitJustificationRequest) =>
      submitStudentJustification(payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: studentQueryKeys.events(),
      })
    },
  })
}
