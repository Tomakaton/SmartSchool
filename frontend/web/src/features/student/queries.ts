import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  getStudentFinalOutcomes,
  getStudentGrades,
  getStudentLessonEvents,
  getStudentParentsInfo,
  getStudentSchedule,
  submitStudentJustification,
} from './api'
import type {
  StudentPagedParams,
  StudentScope,
  SubmitJustificationRequest,
} from './types'

export const studentQueryKeys = {
  all: ['student'] as const,
  schedule: (scope: StudentScope | null) =>
    [
      ...studentQueryKeys.all,
      scope?.institutionId,
      scope?.studentId,
      'schedule',
    ] as const,
  grades: (scope: StudentScope | null, params: StudentPagedParams) =>
    [
      ...studentQueryKeys.all,
      scope?.institutionId,
      scope?.studentId,
      'grades',
      params,
    ] as const,
  finalOutcomes: (scope: StudentScope | null) =>
    [
      ...studentQueryKeys.all,
      scope?.institutionId,
      scope?.studentId,
      'final-outcomes',
    ] as const,
  eventsAll: (scope: StudentScope | null) =>
    [
      ...studentQueryKeys.all,
      scope?.institutionId,
      scope?.studentId,
      'events',
    ] as const,
  events: (scope: StudentScope | null, params: StudentPagedParams) =>
    [...studentQueryKeys.eventsAll(scope), params] as const,
  parentsInfo: (scope: StudentScope | null) =>
    [
      ...studentQueryKeys.all,
      scope?.institutionId,
      scope?.studentId,
      'parents-info',
    ] as const,
}

export function useStudentSchedule(scope: StudentScope | null) {
  return useQuery({
    queryKey: studentQueryKeys.schedule(scope),
    queryFn: () => getStudentSchedule(scope!),
    enabled: Boolean(scope),
  })
}

export function useStudentGrades(
  scope: StudentScope | null,
  params: StudentPagedParams = {},
) {
  return useQuery({
    queryKey: studentQueryKeys.grades(scope, params),
    queryFn: () => getStudentGrades(scope!, params),
    enabled: Boolean(scope),
  })
}

export function useStudentFinalOutcomes(scope: StudentScope | null) {
  return useQuery({
    queryKey: studentQueryKeys.finalOutcomes(scope),
    queryFn: () => getStudentFinalOutcomes(scope!),
    enabled: Boolean(scope),
  })
}

export function useStudentLessonEvents(
  scope: StudentScope | null,
  params: StudentPagedParams = {},
) {
  return useQuery({
    queryKey: studentQueryKeys.events(scope, params),
    queryFn: () => getStudentLessonEvents(scope!, params),
    enabled: Boolean(scope),
  })
}

export function useSubmitStudentJustification(scope: StudentScope | null) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      eventId,
      payload,
    }: {
      eventId: number
      payload: SubmitJustificationRequest
    }) => {
      if (!scope) {
        throw new Error('לא נמצא שיוך תלמיד פעיל.')
      }
      return submitStudentJustification(scope, eventId, payload)
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: studentQueryKeys.eventsAll(scope),
      })
    },
  })
}

export function useStudentParentsInfo(
  scope: StudentScope | null,
  enabled = true,
) {
  return useQuery({
    queryKey: studentQueryKeys.parentsInfo(scope),
    queryFn: () => getStudentParentsInfo(scope!),
    enabled: enabled && Boolean(scope),
    retry: false,
  })
}
