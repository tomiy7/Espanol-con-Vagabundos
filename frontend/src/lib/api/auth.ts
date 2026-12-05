import { apiRequest } from "./http";

export type Role = "admin" | "professor" | "student";

export type MeResponse = {
    id: string;
    username: string;
    email: string;
    phone?: string;
    role: string;
    firstName?: string;
    lastName?: string;
    gender?: string;
    createdAt: string;
};

export type UserDetail = MeResponse;

export function getMe() {
    return apiRequest<MeResponse>("auth", "/auth/me", { auth: true });
}

/** Samo admin. */
export function getAllUsers() {
    return apiRequest<UserDetail[]>("auth", "/auth/admin/users", { auth: true });
}

export function getUserDisplayName(user: Pick<UserDetail, "firstName" | "lastName" | "username">) {
    return [user.firstName, user.lastName].filter(Boolean).join(" ") || user.username;
}

/** Samo admin. Nova uloga vazi tek kad se korisnik ponovo prijavi (ili mu se token osvezi). */
export function changeUserRole(userId: string, role: Role) {
    return apiRequest<UserDetail>("auth", `/auth/admin/users/${userId}/role`, {
        method: "PATCH",
        body: { role },
        auth: true,
    });
}

// --- Potvrda mejla i nova lozinka (FRONTEND-INTEGRATION.md 8a) ---

export type AuthTokens = {
    accessToken: string;
    refreshToken: string;
};

/** Login vraca 403 sa ovim kodom kad je lozinka tacna, a mejl nije potvrdjen. */
export const EMAIL_NOT_CONFIRMED = "EMAIL_NOT_CONFIRMED";
/** Link iz mejla ne vazi, istekao je ili je vec iskoriscen. */
export const INVALID_TOKEN = "INVALID_TOKEN";

/** Uspeh = korisnik je odmah prijavljen (isti odgovor kao login). */
export function confirmEmail(token: string) {
    return apiRequest<AuthTokens>("auth", "/auth/confirm-email", {
        method: "POST",
        body: { token },
    });
}

/** Uvek 200 (ne otkriva da li nalog postoji). Najvise jedan mejl u minutu. */
export function resendConfirmation(email: string) {
    return apiRequest<unknown>("auth", "/auth/resend-confirmation", {
        method: "POST",
        body: { email },
    });
}

/** Uvek 200. Link u mejlu vazi 1 h. */
export function forgotPassword(email: string) {
    return apiRequest<unknown>("auth", "/auth/forgot-password", {
        method: "POST",
        body: { email },
    });
}

export function resetPassword(token: string, password: string, confirmPassword: string) {
    return apiRequest<unknown>("auth", "/auth/reset-password", {
        method: "POST",
        body: { token, password, confirmPassword },
    });
}

/** Admin i profesor (profesor cita kontakt ucenika iz svoje grupe). */
export function getUserById(userId: string) {
    return apiRequest<UserDetail>("auth", `/auth/admin/users/${userId}`, { auth: true });
}
