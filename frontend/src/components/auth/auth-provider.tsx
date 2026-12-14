"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";

import { authApi, onSessionExpired, type LoginRequest, type RegisterRequest, type User } from "@/lib/api";

export type AuthStatus = "loading" | "authenticated" | "anonymous";

interface AuthContextValue {
  status: AuthStatus;
  user: User | null;
  isAdmin: boolean;
  /** Kur nukreipti, jei sesija baigta paspaudus „Atsijungti“ (null – sesija pasibaigė pati). */
  afterLogoutPath: string | null;
  /** Grąžina vartotoją arba „mfa“, jei reikia antrojo žingsnio ({@link AuthContextValue.verifyMfa}). */
  login(request: LoginRequest): Promise<User | "mfa">;
  verifyMfa(code: string): Promise<User>;
  register(request: RegisterRequest): Promise<User>;
  /** Atsijungia; apsaugoti puslapiai po to nukreipia į `redirectTo` (numatyta /login). */
  logout(redirectTo?: string): Promise<void>;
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
  const [afterLogoutPath, setAfterLogoutPath] = useState<string | null>(null);

  const signedIn = useCallback((u: User) => {
    setUserState(u);
    setAfterLogoutPath(null);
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
      afterLogoutPath,
      login: async (request) => {
        const result = await authApi.login(request);
        // User taip pat turi lauką mfaRequired, todėl skiriame pagal el. paštą.
        return "email" in result ? signedIn(result) : "mfa";
      },
      verifyMfa: async (code) => signedIn(await authApi.verifyMfa(code)),
      register: async (request) => signedIn(await authApi.register(request)),
      logout: async (redirectTo = "/login") => {
        setAfterLogoutPath(redirectTo);
        await authApi.logout();
        signedOut();
      },
      setUser: (u) => {
        signedIn(u);
      },
    }),
    [status, user, afterLogoutPath, signedIn, signedOut],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth turi būti naudojamas AuthProvider viduje.");
  return ctx;
}
