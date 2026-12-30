"use client";

import Link from "next/link";
import { useState } from "react";
import { AuthAlert, AuthCard, authButtonClass, authInputClass, authLinkClass } from "../../src/components/AuthCard";
import { authErrorText, forgotPassword } from "../../src/lib/api/auth";
import { isValidEmail } from "../../src/lib/auth/email";

// Backend uvek vraca 200 (ne otkriva da li nalog postoji), pa i poruka uvek glasi "ako postoji...".

export default function ForgotPasswordPage() {
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState("");
    const [sentTo, setSentTo] = useState("");

    async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError("");

        const value = String(new FormData(e.currentTarget).get("email") ?? "").trim();

        if (!isValidEmail(value)) {
            setError("Upiši ispravnu email adresu.");
            return;
        }

        setLoading(true);

        try {
            await forgotPassword(value);
            setSentTo(value);
        } catch (err) {
            setError(authErrorText(err));
        } finally {
            setLoading(false);
        }
    }

    if (sentTo) {
        return (
            <AuthCard
                title="Proveri svoj mejl 📬"
                description={
                    <>
                        Ako postoji nalog sa adresom{" "}
                        <strong className="text-zinc-900">{sentTo}</strong>, poslali smo
                        link za novu lozinku. Link važi 1 sat i može se iskoristiti samo jednom.
                    </>
                }
            >
                <p className="text-sm text-zinc-600">
                    <Link href="/login" className={authLinkClass}>
                        Nazad na prijavu
                    </Link>
                </p>
            </AuthCard>
        );
    }

    return (
        <AuthCard
            title="Zaboravljena lozinka"
            description="Upiši email adresu svog naloga i poslaćemo ti link za novu lozinku."
        >
            {error && <AuthAlert tone="error">{error}</AuthAlert>}

            <form onSubmit={handleSubmit} noValidate className="flex flex-col gap-5">
                <div className="flex flex-col gap-2">
                    <label htmlFor="email" className="text-sm font-medium text-zinc-700">
                        Email adresa
                    </label>
                    <input
                        id="email"
                        type="email"
                        name="email"
                        onChange={() => setError("")}
                        required
                        className={authInputClass}
                    />
                </div>

                <button type="submit" disabled={loading} className={authButtonClass}>
                    {loading ? "Šaljem..." : "Pošalji link"}
                </button>

                <p className="text-center text-sm text-zinc-600">
                    Setio/la si se?{" "}
                    <Link href="/login" className={authLinkClass}>
                        Prijavi se
                    </Link>
                </p>
            </form>
        </AuthCard>
    );
}
