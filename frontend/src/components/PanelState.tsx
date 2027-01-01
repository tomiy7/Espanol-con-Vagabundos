"use client";

import { ERROR_MESSAGES, statusMessage } from "../lib/api/errorMessages";
import { ApiError } from "../lib/api/http";

/** Tekst za korisnika: prvo po kodu greske, zatim po HTTP statusu. */
export function errorText(error: unknown, serviceName: string) {
    if (!(error instanceof ApiError)) return statusMessage(500);
    if (error.status === 0) return `${serviceName} trenutno nije dostupan. Pokušaj ponovo.`;

    // 409 = neko je u medjuvremenu promenio podatke; Groups tada moze poslati kod akcije.
    if (error.status === 409 && !CONFLICT_CODES.has(error.code ?? "")) return statusMessage(409);

    return ERROR_MESSAGES[error.code ?? ""] ?? statusMessage(error.status);
}

// Kodovi za koje 409 nije "osvezi pa pokusaj", nego jasan razlog.
const CONFLICT_CODES = new Set(["ALREADY_OWNED", "PLAN_HAS_PAYMENTS", "USERNAME_EXISTS", "EMAIL_EXISTS"]);

export function LoadingState({ text = "Učitavanje..." }: { text?: string }) {
    return <div className="rounded-2xl bg-white p-6 text-sm text-zinc-500">{text}</div>;
}

export function ErrorState({
    error,
    serviceName,
    onRetry,
}: {
    error: unknown;
    serviceName: string;
    onRetry?: () => void;
}) {
    return (
        <div role="alert" className="rounded-2xl border border-red-200 bg-red-50 p-5 text-sm text-red-700">
            <p>{errorText(error, serviceName)}</p>
            {onRetry && (
                <button
                    type="button"
                    onClick={onRetry}
                    className="mt-3 rounded-full bg-white px-4 py-2 font-medium text-red-700 shadow-sm transition hover:bg-red-100"
                >
                    Pokušaj ponovo
                </button>
            )}
        </div>
    );
}

export function EmptyState({ children }: { children: React.ReactNode }) {
    return (
        <div className="rounded-2xl border border-dashed border-zinc-300 bg-white p-8 text-center text-sm text-zinc-500">
            {children}
        </div>
    );
}
