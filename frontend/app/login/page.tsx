"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { EMAIL_NOT_CONFIRMED } from "../../src/lib/api/auth";
import { ResendConfirmationButton } from "../../src/components/ResendConfirmationButton";
import { AuthAlert, AuthCard, authButtonClass, authInputClass, authLinkClass } from "../../src/components/AuthCard";

export default function LoginPage() {
    const router = useRouter();
    const [form, setForm] = useState({ identifier: "", password: "" });
    const [error, setError] = useState("");
    const [loading, setLoading] = useState(false);
    // Lozinka je tacna, ali mejl jos nije potvrdjen (403 EMAIL_NOT_CONFIRMED)
    const [notConfirmed, setNotConfirmed] = useState(false);

    function handleChange(e: React.ChangeEvent<HTMLInputElement>) {
        setForm({ ...form, [e.target.name]: e.target.value });
    }

    async function handleSubmit(e: React.FormEvent) {
        e.preventDefault();
        setError("");
        setNotConfirmed(false);
        setLoading(true);

        try {
            const res = await fetch(
                `${process.env.NEXT_PUBLIC_AUTH_URL}/auth/login`,
                {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(form),
                }
            );

            const data = await res.json().catch(() => null);

            if (res.status === 403 && data?.error === EMAIL_NOT_CONFIRMED) {
                setNotConfirmed(true);
                return;
            }

            if (!res.ok) {
                setError(
                    data?.message || "Pogrešno korisničko ime ili lozinka"
                );
                return;
            }

            localStorage.setItem("accessToken", data.accessToken);
            localStorage.setItem("refreshToken", data.refreshToken);


            window.dispatchEvent(new Event("auth-change"));

            router.push("/");
        } catch {
            setError("Greška pri povezivanju sa serverom");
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
                    {form.identifier.includes("@") ? (
                        <ResendConfirmationButton email={form.identifier} />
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
                        value={form.identifier}
                        onChange={handleChange}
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
                        value={form.password}
                        onChange={handleChange}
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
