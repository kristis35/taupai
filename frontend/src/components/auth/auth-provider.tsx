"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";

import { ApiError, authApi, tokenStore, type LoginRequest, type RegisterRequest, type User } from "@/lib/api";

export type AuthStatus = "loading" | "authenticated" | "anonymous";

interface AuthContextValue {
  status: AuthStatus;
  user: User | null;
  isAdmin: boolean;
  /** true, jei sesija baigta paspaudus „Atsijungti“ (o ne pasibaigus žetonui). */
  loggedOutByUser: boolean;
  login(request: LoginRequest): Promise<User>;
  register(request: RegisterRequest): Promise<User>;
  logout(): Promise<void>;
  /** Atnaujina vartotojo duomenis kontekste (pvz. pakeitus profilį). */
  setUser(user: User): void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

/**
 * Sesijos būsena visai programai. Paleidus bandoma atkurti sesiją iš atnaujinimo žetono (`/api/auth/me`);
 * jei žetonas nebegalioja (pvz. atjungta kitame įrenginyje), vartotojas tampa anonimiškas.
 */
export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUserState] = useState<User | null>(null);
  const [status, setStatus] = useState<AuthStatus>("loading");
  const [loggedOutByUser, setLoggedOutByUser] = useState(false);

  const signedIn = useCallback((u: User) => {
    setUserState(u);
    setLoggedOutByUser(false);
    setStatus("authenticated");
    return u;
  }, []);

  useEffect(() => {
    let cancelled = false;

    async function restore() {
      if (!tokenStore.getRefreshToken() && !tokenStore.getAccessToken()) {
        if (!cancelled) setStatus("anonymous");
        return;
      }
      try {
        const me = await authApi.me();
        if (!cancelled) signedIn(me);
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) tokenStore.clear();
        if (!cancelled) {
          setUserState(null);
          setStatus("anonymous");
        }
      }
    }

    void restore();
    const unsubscribe = tokenStore.onClear(() => {
      setUserState(null);
      setStatus("anonymous");
    });
    return () => {
      cancelled = true;
      unsubscribe();
    };
  }, [signedIn]);

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user,
      isAdmin: user?.role === "Admin",
      loggedOutByUser,
      login: async (request) => signedIn(await authApi.login(request)),
      register: async (request) => signedIn(await authApi.register(request)),
      logout: async () => {
        setLoggedOutByUser(true);
        await authApi.logout(); // tokenStore.clear() → onClear → anonymous
      },
      setUser: (u) => {
        signedIn(u);
      },
    }),
    [status, user, loggedOutByUser, signedIn],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth turi būti naudojamas AuthProvider viduje.");
  return ctx;
}
