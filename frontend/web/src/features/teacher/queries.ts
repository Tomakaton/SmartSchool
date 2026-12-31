import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  addLessonStudentEvent,
  createClassAssessment,
  getAssessmentGrades,
  getClassAssessments,
  getClassLessonsForDate,
  getLessonAttendance,
  getTeacherClassById,
  getTeacherClasses,
  getTeacherJustificationRequestById,
  getTeacherJustificationRequests,
  removeLessonStudentEvent,
  reviewTeacherJustificationRequest,
  saveAssessmentGrades,
  updateStudentAttendance,
} from './api'
import type {
  AttendanceStatus,
  CreateAssessmentPayload,
  LessonStudentEventType,
  StudentGradeEntryRow,
  TeacherJustificationStatus,
} from './types'

export const teacherQueryKeys = {
  all: ['teacher'] as const,
  classes: () => [...teacherQueryKeys.all, 'classes'] as const,
  classDetail: (classId: string) =>
    [...teacherQueryKeys.classes(), classId] as const,
  classLessons: (classId: string, date: string) =>
    [...teacherQueryKeys.classDetail(classId), 'lessons', date] as const,
  lessonAttendance: (classId: string, lessonId: string) =>
    [...teacherQueryKeys.classDetail(classId), 'attendance', lessonId] as const,
  classAssessments: (classId: string) =>
    [...teacherQueryKeys.classDetail(classId), 'assessments'] as const,
  assessmentGrades: (classId: string, assessmentId: string) =>
    [
      ...teacherQueryKeys.classAssessments(classId),
      assessmentId,
      'grades',
    ] as const,
  justifications: () => [...teacherQueryKeys.all, 'justifications'] as const,
  justificationsList: (status?: TeacherJustificationStatus) =>
    [...teacherQueryKeys.justifications(), 'list', status ?? 'ALL'] as const,
  justificationDetail: (requestId: string) =>
    [...teacherQueryKeys.justifications(), requestId] as const,
}

export function useTeacherClasses() {
  return useQuery({
    queryKey: teacherQueryKeys.classes(),
    queryFn: getTeacherClasses,
  })
}

export function useTeacherClass(classId: string) {
  return useQuery({
    queryKey: teacherQueryKeys.classDetail(classId),
    queryFn: () => getTeacherClassById(classId),
    enabled: Boolean(classId),
  })
}

export function useClassLessons(classId: string, date: string) {
  return useQuery({
    queryKey: teacherQueryKeys.classLessons(classId, date),
    queryFn: () => getClassLessonsForDate(classId, date),
    enabled: Boolean(classId && date),
  })
}

export function useLessonAttendance(classId: string, lessonId: string) {
  return useQuery({
    queryKey: teacherQueryKeys.lessonAttendance(classId, lessonId),
    queryFn: () => getLessonAttendance(classId, lessonId),
    enabled: Boolean(classId && lessonId),
  })
}

export function useUpdateStudentAttendance(classId: string, lessonId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      studentId,
      status,
    }: {
      studentId: string
      status: AttendanceStatus
    }) => updateStudentAttendance(classId, lessonId, studentId, status),
    onSuccess: (updated) => {
      queryClient.setQueryData(
        teacherQueryKeys.lessonAttendance(classId, lessonId),
        updated,
      )
    },
  })
}

export function useAddLessonStudentEvent(classId: string, lessonId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      studentId,
      type,
      note,
    }: {
      studentId: string
      type: LessonStudentEventType
      note?: string
    }) => addLessonStudentEvent(classId, lessonId, studentId, { type, note }),
    onSuccess: (updated) => {
      queryClient.setQueryData(
        teacherQueryKeys.lessonAttendance(classId, lessonId),
        updated,
      )
    },
  })
}

export function useRemoveLessonStudentEvent(classId: string, lessonId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      studentId,
      eventId,
    }: {
      studentId: string
      eventId: string
    }) => removeLessonStudentEvent(classId, lessonId, studentId, eventId),
    onSuccess: (updated) => {
      queryClient.setQueryData(
        teacherQueryKeys.lessonAttendance(classId, lessonId),
        updated,
      )
    },
  })
}

export function useClassAssessments(classId: string) {
  return useQuery({
    queryKey: teacherQueryKeys.classAssessments(classId),
    queryFn: () => getClassAssessments(classId),
    enabled: Boolean(classId),
  })
}

export function useCreateClassAssessment(classId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateAssessmentPayload) =>
      createClassAssessment(classId, payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.classAssessments(classId),
      })
    },
  })
}

export function useAssessmentGrades(classId: string, assessmentId: string) {
  return useQuery({
    queryKey: teacherQueryKeys.assessmentGrades(classId, assessmentId),
    queryFn: () => getAssessmentGrades(classId, assessmentId),
    enabled: Boolean(classId && assessmentId),
  })
}

export function useSaveAssessmentGrades(classId: string, assessmentId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (entries: StudentGradeEntryRow[]) =>
      saveAssessmentGrades(classId, assessmentId, entries),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.classAssessments(classId),
      })
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.assessmentGrades(classId, assessmentId),
      })
    },
  })
}

export function useTeacherJustificationRequests(
  status?: TeacherJustificationStatus,
) {
  return useQuery({
    queryKey: teacherQueryKeys.justificationsList(status),
    queryFn: () => getTeacherJustificationRequests(status),
  })
}

export function useTeacherJustificationRequest(requestId: string) {
  return useQuery({
    queryKey: teacherQueryKeys.justificationDetail(requestId),
    queryFn: () => getTeacherJustificationRequestById(requestId),
    enabled: Boolean(requestId),
  })
}

export function useReviewTeacherJustification(requestId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      decision,
      note,
    }: {
      decision: 'APPROVED' | 'REJECTED'
      note?: string
    }) => reviewTeacherJustificationRequest(requestId, decision, note),
    onSuccess: () => {
      void queryClient.invalidateQueries({
        queryKey: teacherQueryKeys.justifications(),
      })
    },
  })
}
