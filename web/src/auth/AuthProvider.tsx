import { createContext, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { getAuthSession, signIn as startSession, signOut as endSession, subscribeToAuth } from './keycloak'
import type { AuthSession } from './keycloak'

export interface AuthContextValue {
  session: AuthSession
  signIn: (email: string, password: string) => Promise<void>
  signOut: () => Promise<void>
}

interface AuthProviderProps {
  children: ReactNode
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: AuthProviderProps) {
  const [session, setSession] = useState<AuthSession>(getAuthSession)

  useEffect(() => subscribeToAuth(() => setSession(getAuthSession())), [])

  const value = useMemo<AuthContextValue>(() => ({
    session,
    signIn: async (email, password) => {
      await startSession(email, password)
      setSession(getAuthSession())
    },
    signOut: async () => {
      await endSession()
      setSession(getAuthSession())
    },
  }), [session])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext)

  if (!value) {
    throw new Error('AuthProvider is missing.')
  }

  return value
}
