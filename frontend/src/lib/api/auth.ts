import { ApiError, apiRequest } from "./http";
import { emailVariants } from "../auth/email";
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
        if (error.status === 400) return "Proveri unete podatke i pokušaj ponovo.";
    }

    return "Došlo je do greške. Pokušaj ponovo.";
}

/** identifier: korisnicko ime ili mejl. 401 = pogresni podaci, 403 EMAIL_NOT_CONFIRMED = nepotvrdjen mejl. */
export async function login(identifier: string, password: string) {
    const value = identifier.trim();
    const variants = value.includes("@") ? emailVariants(value) : [value];

    for (const [index, variant] of variants.entries()) {
        try {
            return await apiRequest<AuthTokens>("auth", "/auth/login", {
                method: "POST",
                body: { identifier: variant, password },
                isValid: isTokenPair,
            });
        } catch (error) {
            const hasNext = index < variants.length - 1;
            if (!hasNext || !(error instanceof ApiError) || error.status !== 401) throw error;
        }
    }

    throw new ApiError("Pogrešno korisničko ime ili lozinka.", 401);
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
export async function resendConfirmation(email: string) {
    for (const variant of emailVariants(email)) {
        await apiRequest<unknown>("auth", "/auth/resend-confirmation", {
            method: "POST",
            body: { email: variant },
        });
    }
}

/** Uvek 200. Link u mejlu vazi 1 h. */
export async function forgotPassword(email: string) {
    for (const variant of emailVariants(email)) {
        await apiRequest<unknown>("auth", "/auth/forgot-password", {
            method: "POST",
            body: { email: variant },
        });
    }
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
