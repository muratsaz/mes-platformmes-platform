import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { authApi } from '../api/endpoints';
import { registerSessionExpiredHandler } from '../api/client';
import { tokenStorage } from './tokenStorage';
import type { RoleName, UserDto } from '../types/mes';

interface AuthContextValue {
  user: UserDto | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (username: string, password: string) => Promise<UserDto>;
  logout: () => Promise<void>;
  hasRole: (...roles: RoleName[]) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [user, setUser] = useState<UserDto | null>(() => tokenStorage.getUser());
  const [isLoading, setIsLoading] = useState<boolean>(() => Boolean(tokenStorage.getAccessToken()));

  const clearLocalSession = useCallback(() => {
    tokenStorage.clear();
    setUser(null);
    queryClient.clear();
  }, [queryClient]);

  useEffect(() => {
    registerSessionExpiredHandler(() => {
      setUser(null);
      queryClient.clear();
    });
  }, [queryClient]);

  useEffect(() => {
    const token = tokenStorage.getAccessToken();
    if (!token) {
      setIsLoading(false);
      return;
    }

    let cancelled = false;

    authApi
      .me()
      .then((freshUser) => {
        if (cancelled) return;
        tokenStorage.setUser(freshUser);
        setUser(freshUser);
      })
      .catch(() => {
        if (cancelled) return;
        clearLocalSession();
      })
      .finally(() => {
        if (!cancelled) {
          setIsLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [clearLocalSession]);

  const login = useCallback(async (username: string, password: string): Promise<UserDto> => {
    const response = await authApi.login({ username, password });
    tokenStorage.setSession(response.accessToken, response.refreshToken, response.user);
    setUser(response.user);
    return response.user;
  }, []);

  const logout = useCallback(async (): Promise<void> => {
    try {
      if (tokenStorage.getAccessToken()) {
        await authApi.revoke();
      }
    } catch {
      // Ignore revoke network errors during logout
    } finally {
      clearLocalSession();
    }
  }, [clearLocalSession]);

  const hasRole = useCallback(
    (...roles: RoleName[]): boolean => {
      if (!user) return false;
      return roles.includes(user.roleName as RoleName);
    },
    [user],
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isAuthenticated: Boolean(user && tokenStorage.getAccessToken()),
      isLoading,
      login,
      logout,
      hasRole,
    }),
    [user, isLoading, login, logout, hasRole],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return ctx;
}
