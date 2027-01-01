// Zajednicki poziv ka backend servisima: adresa, token, citanje gresaka.
// Svi novi pozivi (placanja, moji kursevi, lekcije, progres) idu preko apiRequest.

import { getApiBaseUrl, type ApiService } from "./config";
import { REQUEST_TIMEOUT_MS } from "./timeout";
import { isSessionUnreachable, refreshSession } from "../auth/session";
import { clearTokens, getAccessToken, readStoredAccessToken } from "../auth/tokens";

export class ApiError extends Error {
    /** HTTP status; 0 znaci da server nije dostupan. */
    readonly status: number;
    /** Kod greske sa backend-a, npr. "INVALID_PAYMENT". */
    readonly code?: string;
    /** Ceo odgovor servera, ako treba nesto posebno da se procita. */
    readonly data: unknown;

    constructor(message: string, status: number, data: unknown = null, code?: string) {
        super(message);
        this.name = "ApiError";
        this.status = status;
        this.data = data;
        this.code = code;
    }
}

type ApiRequestOptions = Omit<RequestInit, "body" | "headers"> & {
    /** Salje se kao JSON. */
    body?: unknown;
    headers?: Record<string, string>;
    /** Dodaje "Authorization: Bearer <token>". */
    auth?: boolean;
    /** Odgovor je fajl (npr. PDF): vraca se Blob umesto JSON-a. */
    blob?: boolean;
    /** Proverava oblik uspesnog odgovora; neispravan odgovor postaje ApiError umesto da obori stranu. */
    isValid?: (data: unknown) => boolean;
};

/** Da li je odgovor objekat koji ima niz u svakom od navedenih polja. */
export function hasArrays(data: unknown, ...keys: string[]) {
    return keys.every((key) => Array.isArray((data as Record<string, unknown> | null)?.[key]));
}

const NETWORK_ERROR_MESSAGE = "Greška pri povezivanju sa serverom. Pokušaj ponovo.";
const DEFAULT_ERROR_MESSAGE = "Došlo je do greške. Pokušaj ponovo.";
const BAD_RESPONSE_MESSAGE = "Server je poslao neispravan odgovor. Pokušaj ponovo.";
const NOT_LOGGED_IN_MESSAGE = "Potrebno je da se prijaviš.";

// Auth vraca { error, message }, ostali ProblemDetails { detail, code },
// a ASP.NET validacija { title, errors }.
function getErrorMessage(data: unknown): string | undefined {
    if (!data || typeof data !== "object") {
        return undefined;
    }

    const body = data as { message?: unknown; detail?: unknown; errors?: unknown; title?: unknown };

    if (typeof body.message === "string" && body.message) {
        return body.message;
    }

    if (typeof body.detail === "string" && body.detail) {
        return body.detail;
    }

    if (body.errors && typeof body.errors === "object") {
        const messages = Object.values(body.errors as Record<string, unknown>)
            .flat()
            .filter((message): message is string => typeof message === "string");

        if (messages.length > 0) {
            return messages.join(" ");
        }
    }

    if (typeof body.title === "string" && body.title) {
        return body.title;
    }

    return undefined;
}

function getErrorCode(data: unknown): string | undefined {
    if (data && typeof data === "object") {
        const { error, code } = data as { error?: unknown; code?: unknown };

        if (typeof error === "string") {
            return error;
        }

        if (typeof code === "string") {
            return code;
        }
    }

    return undefined;
}

async function parseBody(response: Response): Promise<unknown> {
    const text = await response.text();

    if (!text) {
        return null;
    }

    try {
        return JSON.parse(text);
    } catch {
        return text;
    }
}

export async function apiRequest<T>(
    service: ApiService,
    path: string,
    options: ApiRequestOptions = {}
): Promise<T> {
    const { body, headers = {}, auth = false, blob = false, isValid, ...init } = options;
    const baseUrl = getApiBaseUrl(service);

    if (!baseUrl) {
        throw new ApiError(`Adresa servisa "${service}" nije podešena.`, 0);
    }

    const requestHeaders: Record<string, string> = { ...headers };

    if (body !== undefined) {
        requestHeaders["Content-Type"] = "application/json";
    }

    let token: string | null = null;

    if (auth) {
        token = getAccessToken();

        if (!token && readStoredAccessToken() && (await refreshSession())) {
            token = getAccessToken();
        }

        if (!token && isSessionUnreachable()) {
            throw new ApiError(NETWORK_ERROR_MESSAGE, 0);
        }

        if (!token) {
            throw new ApiError(NOT_LOGGED_IN_MESSAGE, 401);
        }
    }

    async function send() {
        if (token) {
            requestHeaders.Authorization = `Bearer ${token}`;
        }

        try {
            const response = await fetch(`${baseUrl}${path}`, {
                ...init,
                headers: requestHeaders,
                body: body === undefined ? undefined : JSON.stringify(body),
                // Fajl (npr. e-knjiga) sme da se preuzima duze.
                signal: AbortSignal.timeout(blob ? 120_000 : REQUEST_TIMEOUT_MS),
            });

            return { response, data: blob && response.ok ? await response.blob() : await parseBody(response) };
        } catch {
            throw new ApiError(NETWORK_ERROR_MESSAGE, 0);
        }
    }

    let { response, data } = await send();

    // Server je odbio token (npr. sat na racunaru kasni): obnovi sesiju i probaj jos jednom.
    if (response.status === 401 && auth) {
        if (await refreshSession(token)) {
            token = getAccessToken();
            ({ response, data } = await send());

            // Ni nov token ne vazi: odjavi korisnika svuda na sajtu.
            if (response.status === 401 && readStoredAccessToken() === token) {
                clearTokens();
            }
        } else if (isSessionUnreachable()) {
            throw new ApiError(NETWORK_ERROR_MESSAGE, 0);
        }
    }

    if (!response.ok) {
        throw new ApiError(
            getErrorMessage(data) ?? DEFAULT_ERROR_MESSAGE,
            response.status,
            data,
            getErrorCode(data)
        );
    }

    if (isValid && !isValid(data)) {
        throw new ApiError(BAD_RESPONSE_MESSAGE, 502, data);
    }

    return data as T;
}
