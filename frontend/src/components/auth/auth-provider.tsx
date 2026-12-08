"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";

import { authApi, onSessionExpired, type LoginRequest, type RegisterRequest, type User } from "@/lib/api";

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
 * Sesijos būsena visai programai. Sesija – HttpOnly slapukuose, todėl paleidus ji atkuriama per `/api/auth/me`
 * (401 – neprisijungęs). Jei vėliau sesija pasibaigia (pvz. atjungta kitame įrenginyje), vartotojas tampa anonimiškas.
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

  const signedOut = useCallback(() => {
    setUserState(null);
    setStatus("anonymous");
  }, []);

  useEffect(() => {
    let cancelled = false;
    authApi.me().then(
      (me) => {
        if (!cancelled) signedIn(me);
      },
      () => {
        if (!cancelled) signedOut();
      },
    );

    const unsubscribe = onSessionExpired(signedOut);
    return () => {
      cancelled = true;
      unsubscribe();
    };
  }, [signedIn, signedOut]);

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
        await authApi.logout();
        signedOut();
      },
      setUser: (u) => {
        signedIn(u);
      },
    }),
    [status, user, loggedOutByUser, signedIn, signedOut],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth turi būti naudojamas AuthProvider viduje.");
  return ctx;
}
