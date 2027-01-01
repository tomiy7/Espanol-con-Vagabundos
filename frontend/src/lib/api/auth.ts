import { ApiError, apiRequest } from "./http";
import { isTokenPair, type AuthTokens } from "../auth/tokens";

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
    return apiRequest<MeResponse>("auth", "/auth/me", {
        auth: true,
        isValid: (data) => typeof (data as MeResponse | null)?.username === "string",
    });
}

/** Samo admin. */
export function getAllUsers() {
    return apiRequest<UserDetail[]>("auth", "/auth/admin/users", { auth: true, isValid: Array.isArray });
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

/** Login vraca 403 sa ovim kodom kad je lozinka tacna, a mejl nije potvrdjen. */
export const EMAIL_NOT_CONFIRMED = "EMAIL_NOT_CONFIRMED";
/** Link iz mejla ne vazi, istekao je ili je vec iskoriscen. */
export const INVALID_TOKEN = "INVALID_TOKEN";

/** Auth vraca poruke na engleskom, pa korisniku prikazujemo nas tekst. */
export function authErrorText(error: unknown) {
    if (error instanceof ApiError) {
        if (error.status === 0) return error.message;
        if (error.status === 429) return "Previše pokušaja. Sačekaj minut pa pokušaj ponovo.";
        if (error.status === 400) return "Proveri unete podatke i pokušaj ponovo.";
    }

    return "Došlo je do greške. Pokušaj ponovo.";
}

/** identifier: korisnicko ime ili mejl. 401 = pogresni podaci, 403 EMAIL_NOT_CONFIRMED = nepotvrdjen mejl. */
export function login(identifier: string, password: string) {
    return apiRequest<AuthTokens>("auth", "/auth/login", {
        method: "POST",
        body: { identifier: identifier.trim(), password },
        isValid: isTokenPair,
    });
}

/** Uspeh = korisnik je odmah prijavljen (isti odgovor kao login). */
export function confirmEmail(token: string) {
    return apiRequest<AuthTokens>("auth", "/auth/confirm-email", {
        method: "POST",
        body: { token },
        isValid: isTokenPair,
    });
}

/** Uvek 200 (ne otkriva da li nalog postoji). Najvise jedan mejl u minutu. */
export function resendConfirmation(email: string) {
    return apiRequest<unknown>("auth", "/auth/resend-confirmation", {
        method: "POST",
        body: { email: email.trim() },
    });
}

/** Uvek 200. Link u mejlu vazi 1 h. */
export function forgotPassword(email: string) {
    return apiRequest<unknown>("auth", "/auth/forgot-password", {
        method: "POST",
        body: { email: email.trim() },
    });
}

export function resetPassword(token: string, password: string, confirmPassword: string) {
    return apiRequest<unknown>("auth", "/auth/reset-password", {
        method: "POST",
        body: { token, password, confirmPassword },
    });
}

// --- Pretraga ljudi (bez admin prava) ---

export type Professor = { id: string; fullName: string };

/** Prijavljen korisnik: profesori za izbor, bez kontakata. */
export function getProfessors() {
    return apiRequest<Professor[]>("auth", "/auth/professors", { auth: true, isValid: Array.isArray });
}

export type StudentSearchResult = { id: string; fullName: string; username: string; email: string };

export const STUDENT_SEARCH_MIN = 3;
export const STUDENT_SEARCH_MAX = 100;

/** Osoblje: najvise 20 ucenika po imenu, korisnickom imenu ili mejlu. */
export function searchStudents(query: string) {
    return apiRequest<StudentSearchResult[]>("auth", `/auth/users/search?q=${encodeURIComponent(query)}`, {
        auth: true,
        isValid: Array.isArray,
    });
}
