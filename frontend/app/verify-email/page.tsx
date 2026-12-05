"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useRef, useState } from "react";
import { AuthAlert, AuthCard, authButtonClass, authInputClass, authLinkClass } from "../../src/components/AuthCard";
import { ResendConfirmationButton } from "../../src/components/ResendConfirmationButton";
import { confirmEmail, INVALID_TOKEN } from "../../src/lib/api/auth";
import { ApiError } from "../../src/lib/api/http";
import { setTokens } from "../../src/lib/auth/tokens";

// Link iz mejla posle registracije: /verify-email?token=...
// Uspeh = korisnik je odmah prijavljen i ide na pocetnu.

type Status = "loading" | "success" | "invalid" | "error";

function VerifyEmail() {
    const router = useRouter();
    const token = useSearchParams().get("token") ?? "";

    const [status, setStatus] = useState<Status>(token ? "loading" : "invalid");
    const [error, setError] = useState("");
    const [email, setEmail] = useState("");

    // Token je jednokratan: React u dev modu pokrece effect dvaput, pa saljemo samo jednom.
    const sentToken = useRef<string | null>(null);

    useEffect(() => {
        if (!token || sentToken.current === token) {
            return;
        }

        sentToken.current = token;

        confirmEmail(token)
            .then((tokens) => {
                setTokens(tokens.accessToken, tokens.refreshToken);
                setStatus("success");
                setTimeout(() => router.push("/"), 1500);
            })
            .catch((err) => {
                if (err instanceof ApiError && (err.code === INVALID_TOKEN || err.status === 400)) {
                    setStatus("invalid");
                    return;
                }

                setStatus("error");
                setError(err instanceof ApiError ? err.message : "Došlo je do greške. Pokušaj ponovo.");
            });
    }, [token, router]);

    if (status === "loading") {
        return (
            <AuthCard
                badge="Potvrda naloga"
                title="Potvrđujem tvoju adresu..."
                description="Samo trenutak."
            />
        );
    }

    if (status === "success") {
        return (
            <AuthCard
                badge="Potvrda naloga"
                title="Email je potvrđen 🎉"
                description="Prijavljen/a si. Vodimo te na početnu stranu..."
            >
                <Link href="/" className={authLinkClass}>
                    Idi na početnu
                </Link>
            </AuthCard>
        );
    }

    if (status === "error") {
        return (
            <AuthCard badge="Potvrda naloga" title="Potvrda nije uspela">
                <AuthAlert tone="error">{error}</AuthAlert>
                <button
                    type="button"
                    onClick={() => window.location.reload()}
                    className={authButtonClass}
                >
                    Pokušaj ponovo
                </button>
            </AuthCard>
        );
    }

    return (
        <AuthCard
            badge="Potvrda naloga"
            title="Link više ne važi"
            description="Link je istekao (važi 24 h), već je iskorišćen ili je zamenjen novijim. Ako si već potvrdio/la nalog, samo se prijavi. U suprotnom zatraži novi link."
        >
            <div className="flex flex-col gap-4">
                <label htmlFor="email" className="text-sm font-medium text-zinc-700">
                    Email adresa naloga
                </label>
                <input
                    id="email"
                    type="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    className={authInputClass}
                />

                <ResendConfirmationButton email={email} />

                <p className="text-sm text-zinc-600">
                    Već potvrđen nalog?{" "}
                    <Link href="/login" className={authLinkClass}>
                        Prijavi se
                    </Link>
                </p>
            </div>
        </AuthCard>
    );
}

export default function VerifyEmailPage() {
    return (
        <Suspense fallback={<AuthCard badge="Potvrda naloga" title="Učitavanje..." />}>
            <VerifyEmail />
        </Suspense>
    );
}
