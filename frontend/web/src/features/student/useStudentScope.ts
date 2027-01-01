import { useMemo } from 'react'
import { useAuth } from '@/app/authContextValue'
import type { StudentScope } from './types'

export function useStudentScope(): {
  scope: StudentScope | null
  institutionName: string | null
} {
  const { user, memberships } = useAuth()

  return useMemo(() => {
    const studentMembership = memberships.find((m) => m.role === 'STUDENT')
    if (!user?.id || !studentMembership) {
      return { scope: null, institutionName: null }
    }
    return {
      scope: {
        institutionId: studentMembership.institutionId,
        studentId: user.id,
      },
      institutionName: studentMembership.institutionName,
    }
  }, [user, memberships])
}
