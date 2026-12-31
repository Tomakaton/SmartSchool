import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { LessonEventType } from '@/shared/api'
import {
  createOfferingAssessment,
  deleteLessonEvent,
  deleteOfferingAssessment,
  ensureOfferingLesson,
  getAggregatedTeacherJustifications,
  getAssessmentResults,
  getJustificationRequestDetail,
  getLessonEvents,
  getOfferingAssessments,
  getOfferingLessonTemplates,
  getOfferingStudents,
  getTeacherCourseOfferings,
  publishAssessment,
  recordAssessmentScore,
  reviewJustificationRequest,
  upsertLessonEvents,
} from './api'
import type {
  CreateAssessmentRequest,
  EnsureLessonRequest,
  TeacherScope,
} from './types'

export const teacherQueryKeys = {
  all: (scope: TeacherScope | null) =>
    ['teacher', scope?.institutionId ?? 'none', scope?.teacherId ?? 'none'] as const,
  offerings: (scope: TeacherScope | null) =>
    [...teacherQueryKeys.all(scope), 'offerings'] as const,
  offeringStudents: (scope: TeacherScope | null, offeringId: string) =>
    [...teacherQueryKeys.offerings(scope), offeringId, 'students'] as const,
  offeringLessonTemplates: (scope: TeacherScope | null, offeringId: string) =>
    [...teacherQueryKeys.offerings(scope), offeringId, 'templates'] as const,
  ensuredLesson: (
    scope: TeacherScope | null,
    offeringId: string,
    payload: EnsureLessonRequest | null,
  ) =>
    [
      ...teacherQueryKeys.offerings(scope),
      offeringId,
      'lesson-instance',
      payload?.date ?? '',
      payload?.startTime ?? '',
      payload?.endTime ?? '',
    ] as const,
  lessonEvents: (
    scope: TeacherScope | null,
    offeringId: string,
    lessonId: string,
  ) =>
    [
      ...teacherQueryKeys.offerings(scope),
      offeringId,
      'lessons',
      lessonId,
      'events',
    ] as const,
  offeringAssessments: (scope: TeacherScope | null, offeringId: string) =>
    [...teacherQueryKeys.offerings(scope), offeringId, 'assessments'] as const,
  assessmentResults: (
    scope: TeacherScope | null,
    offeringId: string,
    assessmentId: string,
  ) =>
    [
      ...teacherQueryKeys.offeringAssessments(scope, offeringId),
      assessmentId,
      'results',
    ] as const,
  justifications: (scope: TeacherScope | null) =>
    [...teacherQueryKeys.all(scope), 'justifications'] as const,
  justificationsList: (scope: TeacherScope | null, wasHandled?: boolean) =>
    [
      ...teacherQueryKeys.justifications(scope),
      'list',
      wasHandled === undefined ? 'ALL' : String(wasHandled),
    ] as const,
  justificationDetail: (
    scope: TeacherScope | null,
    offeringId: string,
    requestId: number,
  ) =>
    [
      ...teacherQueryKeys.justifications(scope),
      offeringId,
      requestId,
    ] as const,
}

export function useTeacherCourseOfferings(scope: TeacherScope | null) {
  return useQuery({
    queryKey: teacherQueryKeys.offerings(scope),
    queryFn: () => getTeacherCourseOfferings(scope!),
    enabled: scope !== null,
  })
}

export function useOfferingStudents(
  scope: TeacherScope | null,
  offeringId: string,
) {
  return useQuery({
    queryKey: teacherQueryKeys.offeringStudents(scope, offeringId),
    queryFn: () => getOfferingStudents(scope!, offeringId),
    enabled: scope !== null && Boolean(offeringId),
  })
}

export function useOfferingLessonTemplates(
  scope: TeacherScope | null,
  offeringId: string,
) {
  return useQuery({
    queryKey: teacherQueryKeys.offeringLessonTemplates(scope, offeringId),
    queryFn: () => getOfferingLessonTemplates(scope!, offeringId),
    enabled: scope !== null && Boolean(offeringId),
  })
}

export function useEnsuredLesson(
  scope: TeacherScope | null,
  offeringId: string,
  payload: EnsureLessonRequest | null,
) {
  return useQuery({
    queryKey: teacherQueryKeys.ensuredLesson(scope, offeringId, payload),
    queryFn: () => ensureOfferingLesson(scope!, offeringId, payload!),
    enabled: scope !== null && Boolean(offeringId) && payload !== null,
  })
}

export function useLessonEvents(
  scope: TeacherScope | null,
  offeringId: string,
  lessonId: string,
) {
  return useQuery({
    queryKey: teacherQueryKeys.lessonEvents(scope, offeringId, lessonId),
    queryFn: () => getLessonEvents(scope!, offeringId, lessonId),
    enabled: scope !== null && Boolean(offeringId) && Boolean(lessonId),
  })
}

export function useUpsertLessonEvent(
  scope: TeacherScope | null,
  offeringId: string,
  lessonId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      studentId,
      type,
    }: {
      studentId: string
      type: LessonEventType
    }) =>
      upsertLessonEvents(scope!, offeringId, lessonId, {
        events: [{ studentId, type }],
      }),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.lessonEvents(scope, offeringId, lessonId),
      })
    },
  })
}

export function useDeleteLessonEvent(
  scope: TeacherScope | null,
  offeringId: string,
  lessonId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (eventId: number) =>
      deleteLessonEvent(scope!, offeringId, lessonId, eventId),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.lessonEvents(scope, offeringId, lessonId),
      })
    },
  })
}

export function useOfferingAssessments(
  scope: TeacherScope | null,
  offeringId: string,
) {
  return useQuery({
    queryKey: teacherQueryKeys.offeringAssessments(scope, offeringId),
    queryFn: () => getOfferingAssessments(scope!, offeringId),
    enabled: scope !== null && Boolean(offeringId),
  })
}

export function useCreateOfferingAssessment(
  scope: TeacherScope | null,
  offeringId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateAssessmentRequest) =>
      createOfferingAssessment(scope!, offeringId, payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.offeringAssessments(scope, offeringId),
      })
    },
  })
}

export function useDeleteOfferingAssessment(
  scope: TeacherScope | null,
  offeringId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (assessmentId: string) =>
      deleteOfferingAssessment(scope!, offeringId, assessmentId),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.offeringAssessments(scope, offeringId),
      })
    },
  })
}

export function useAssessmentResults(
  scope: TeacherScope | null,
  offeringId: string,
  assessmentId: string,
) {
  return useQuery({
    queryKey: teacherQueryKeys.assessmentResults(
      scope,
      offeringId,
      assessmentId,
    ),
    queryFn: () => getAssessmentResults(scope!, offeringId, assessmentId),
    enabled: scope !== null && Boolean(offeringId) && Boolean(assessmentId),
  })
}

export function useRecordAssessmentScores(
  scope: TeacherScope | null,
  offeringId: string,
  assessmentId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (
      entries: readonly { studentId: string; rawScore: number }[],
    ) => {
      await Promise.all(
        entries.map((entry) =>
          recordAssessmentScore(scope!, offeringId, entry.studentId, assessmentId, {
            rawScore: entry.rawScore,
          }),
        ),
      )
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.assessmentResults(
          scope,
          offeringId,
          assessmentId,
        ),
      })
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.offeringAssessments(scope, offeringId),
      })
    },
  })
}

export function usePublishAssessment(
  scope: TeacherScope | null,
  offeringId: string,
  assessmentId: string,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (isPublished: boolean) =>
      publishAssessment(scope!, offeringId, assessmentId, { isPublished }),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.offeringAssessments(scope, offeringId),
      })
    },
  })
}

export function useAggregatedTeacherJustifications(
  scope: TeacherScope | null,
  wasHandled?: boolean,
) {
  const offeringsQuery = useTeacherCourseOfferings(scope)
  const offerings = offeringsQuery.data ?? []

  return useQuery({
    queryKey: [
      ...teacherQueryKeys.justificationsList(scope, wasHandled),
      offerings.map((o) => o.id).join(','),
    ],
    queryFn: () =>
      getAggregatedTeacherJustifications(scope!, offerings, wasHandled),
    enabled: scope !== null && offeringsQuery.isSuccess,
  })
}

export function useJustificationRequestDetail(
  scope: TeacherScope | null,
  offeringId: string,
  requestId: number,
) {
  return useQuery({
    queryKey: teacherQueryKeys.justificationDetail(scope, offeringId, requestId),
    queryFn: () => getJustificationRequestDetail(scope!, offeringId, requestId),
    enabled:
      scope !== null && Boolean(offeringId) && Number.isFinite(requestId),
  })
}

export function useReviewJustificationRequest(
  scope: TeacherScope | null,
  offeringId: string,
  requestId: number,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (isJustified: boolean) =>
      reviewJustificationRequest(scope!, offeringId, requestId, {
        isJustified,
      }),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.justifications(scope),
      })
    },
  })
}
