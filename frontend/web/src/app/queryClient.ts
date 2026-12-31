import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/shared/api'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
      retry: (failureCount, error) => {
        if (
          error instanceof ApiError &&
          (error.isUnauthorized || error.isForbidden || error.isNotFound)
        ) {
          return false
        }
        return failureCount < 1
      },
    },
  },
})
