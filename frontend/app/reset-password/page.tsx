"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { AuthAlert, AuthCard, authButtonClass, authInputClass, authLinkClass } from "../../src/components/AuthCard";
import { INVALID_TOKEN, resetPassword } from "../../src/lib/api/auth";
import { ApiError } from "../../src/lib/api/http";
import { getPasswordProblems } from "../../src/lib/auth/password";

// Link iz mejla: /reset-password?token=...
// Uspeh odjavljuje sve uredjaje, pa korisnik ide na prijavu sa novom lozinkom.

function ResetPassword() {
    const token = useSearchParams().get("token") ?? "";

    const [password, setPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState("");
    const [invalidLink, setInvalidLink] = useState(!token);
    const [done, setDone] = useState(false);

    async function handleSubmit(e: React.FormEvent) {
        e.preventDefault();
        setError("");

        const problems = getPasswordProblems(password);

        if (problems.length > 0) {
            setError(`Lozinka mora imati: ${problems.join(", ")}.`);
            return;
        }

        if (password !== confirmPassword) {
            setError("Lozinke se ne podudaraju.");
            return;
        }

        setLoading(true);

        try {
            await resetPassword(token, password, confirmPassword);
            setDone(true);
        } catch (err) {
            if (err instanceof ApiError && err.code === INVALID_TOKEN) {
                setInvalidLink(true);
                return;
            }

            setError(err instanceof ApiError ? err.message : "Došlo je do greške. Pokušaj ponovo.");
        } finally {
            setLoading(false);
        }
    }

    if (done) {
        return (
            <AuthCard
                badge="Nova lozinka"
                title="Lozinka je promenjena ✅"
                description="Odjavili smo te sa svih uređaja. Prijavi se novom lozinkom."
            >
                <Link href="/login" className={authButtonClass + " inline-block text-center"}>
                    Prijavi se →
                </Link>
            </AuthCard>
        );
    }

    if (invalidLink) {
        return (
            <AuthCard
                badge="Nova lozinka"
                title="Link više ne važi"
                description="Link je istekao (važi 1 sat) ili je već iskorišćen. Zatraži novi."
            >
                <Link href="/forgot-password" className={authLinkClass}>
                    Pošalji mi novi link
                </Link>
            </AuthCard>
        );
    }

    return (
        <AuthCard
            badge="Nova lozinka"
            title="Postavi novu lozinku"
            description="Najmanje 8 karaktera, sa malim i velikim slovom, brojem i specijalnim karakterom."
        >
            {error && <AuthAlert tone="error">{error}</AuthAlert>}

            <form onSubmit={handleSubmit} noValidate className="flex flex-col gap-5">
                <div className="flex flex-col gap-2">
                    <label htmlFor="password" className="text-sm font-medium text-zinc-700">
                        Nova lozinka
                    </label>
                    <input
                        id="password"
                        type="password"
                        autoComplete="new-password"
                        value={password}
                        onChange={(e) => {
                            setPassword(e.target.value);
                            setError("");
                        }}
                        required
                        className={authInputClass}
                    />
                </div>

                <div className="flex flex-col gap-2">
                    <label htmlFor="confirmPassword" className="text-sm font-medium text-zinc-700">
                        Ponovi lozinku
                    </label>
                    <input
                        id="confirmPassword"
                        type="password"
                        autoComplete="new-password"
                        value={confirmPassword}
                        onChange={(e) => {
                            setConfirmPassword(e.target.value);
                            setError("");
                        }}
                        required
                        className={authInputClass}
                    />
                </div>

                <button type="submit" disabled={loading} className={authButtonClass}>
                    {loading ? "Čuvam..." : "Sačuvaj lozinku →"}
                </button>
            </form>
        </AuthCard>
    );
}

export default function ResetPasswordPage() {
    return (
        <Suspense fallback={<AuthCard badge="Nova lozinka" title="Učitavanje..." />}>
            <ResetPassword />
        </Suspense>
    );
}
