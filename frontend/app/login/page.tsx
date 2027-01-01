"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { authErrorText, EMAIL_NOT_CONFIRMED, login } from "../../src/lib/api/auth";
import { ApiError } from "../../src/lib/api/http";
import { readNextPath } from "../../src/lib/nextPath";
import { setTokens } from "../../src/lib/auth/tokens";
import { ResendConfirmationButton } from "../../src/components/ResendConfirmationButton";
import { AuthAlert, AuthCard, authButtonClass, authInputClass, authLinkClass } from "../../src/components/AuthCard";

export default function LoginPage() {
    const router = useRouter();
    // Polja nisu kontrolisana (bez value): tekst upisan pre nego sto se JavaScript ucita ostaje sacuvan.
    const [identifier, setIdentifier] = useState("");
    const [error, setError] = useState("");
    const [loading, setLoading] = useState(false);
    // Lozinka je tacna, ali mejl jos nije potvrdjen (403 EMAIL_NOT_CONFIRMED)
    const [notConfirmed, setNotConfirmed] = useState(false);

    async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
        e.preventDefault();

        const data = new FormData(e.currentTarget);
        const enteredIdentifier = String(data.get("identifier") ?? "").trim();

        setIdentifier(enteredIdentifier);
        setError("");
        setNotConfirmed(false);
        setLoading(true);

        try {
            const tokens = await login(enteredIdentifier, String(data.get("password") ?? ""));

            setTokens(tokens.accessToken, tokens.refreshToken);
            router.push(readNextPath());
        } catch (err) {
            if (err instanceof ApiError && err.code === EMAIL_NOT_CONFIRMED) {
                setNotConfirmed(true);
            } else if (err instanceof ApiError && err.status === 401) {
                setError("Pogrešno korisničko ime ili lozinka.");
            } else {
                setError(authErrorText(err));
            }
        } finally {
            setLoading(false);
        }
    }

    return (
        <AuthCard title="Prijava">
            {error && <AuthAlert tone="error">{error}</AuthAlert>}

            {notConfirmed && (
                <div className="mb-6 flex flex-col gap-2 rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
                    <p>
                        Tvoja email adresa još nije potvrđena. Klikni na link
                        iz mejla koji smo ti poslali posle registracije.
                    </p>
                    {identifier.includes("@") ? (
                        <ResendConfirmationButton email={identifier} />
                    ) : (
                        <p>
                            Za novi link upiši svoju email adresu (umesto
                            korisničkog imena) i klikni „Prijavi se” ponovo.
                        </p>
                    )}
                </div>
            )}

            <form onSubmit={handleSubmit} className="flex flex-col gap-5">
                <div className="flex flex-col gap-2">
                    <label htmlFor="identifier" className="text-sm font-medium text-zinc-700">
                        Email ili korisničko ime
                    </label>
                    <input
                        id="identifier"
                        name="identifier"
                        autoComplete="username"
                        className={authInputClass}
                        required
                    />
                </div>

                <div className="flex flex-col gap-2">
                    <div className="flex items-baseline justify-between gap-3">
                        <label htmlFor="password" className="text-sm font-medium text-zinc-700">
                            Lozinka
                        </label>
                        <Link href="/forgot-password" className="text-sm text-zinc-600 underline underline-offset-4 hover:text-zinc-900">
                            Zaboravljena lozinka?
                        </Link>
                    </div>
                    <input
                        id="password"
                        name="password"
                        type="password"
                        autoComplete="current-password"
                        className={authInputClass}
                        required
                    />
                </div>

                <button type="submit" disabled={loading} className={authButtonClass}>
                    {loading ? "Prijavljujem..." : "Prijavi se"}
                </button>

                <p className="text-center text-sm text-zinc-600">
                    Nemaš nalog?{" "}
                    <Link href="/register" className={authLinkClass}>
                        Registruj se
                    </Link>
                </p>
            </form>
        </AuthCard>
    );
}
