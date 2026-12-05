"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { EMAIL_NOT_CONFIRMED } from "../../src/lib/api/auth";
import { ResendConfirmationButton } from "../../src/components/ResendConfirmationButton";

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
        <div className="flex flex-col flex-1 items-center bg-zinc-50 dark:bg-black px-6 py-16">
            <form
                onSubmit={handleSubmit}
                className="w-full max-w-sm flex flex-col gap-4"
            >
                <h1 className="text-2xl font-semibold mb-2 text-black dark:text-zinc-50">
                    Prijava
                </h1>

                {error && (
                    <p className="text-red-600 dark:text-red-400 text-sm">
                        {error}
                    </p>
                )}

                {notConfirmed && (
                    <div className="flex flex-col gap-2 rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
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

                <input
                    name="identifier"
                    placeholder="Email ili korisničko ime"
                    value={form.identifier}
                    onChange={handleChange}
                    className="border border-zinc-300 dark:border-zinc-700 rounded-md p-2 bg-white dark:bg-zinc-900"
                    required
                />

                <input
                    name="password"
                    type="password"
                    placeholder="Lozinka"
                    value={form.password}
                    onChange={handleChange}
                    className="border border-zinc-300 dark:border-zinc-700 rounded-md p-2 bg-white dark:bg-zinc-900"
                    required
                />

                <Link
                    href="/forgot-password"
                    className="self-end text-sm underline text-zinc-600 dark:text-zinc-400"
                >
                    Zaboravljena lozinka?
                </Link>

                <button
                    type="submit"
                    disabled={loading}
                    className="rounded-full bg-black text-white dark:bg-white dark:text-black py-2 font-medium mt-2 disabled:opacity-50"
                >
                    {loading ? "Prijavljujem..." : "Prijavi se"}
                </button>

                <p className="text-sm text-zinc-600 dark:text-zinc-400 text-center">
                    Nemaš nalog?{" "}
                    <Link
                        href="/register"
                        className="underline font-medium text-black dark:text-white"
                    >
                        Registruj se
                    </Link>
                </p>
            </form>
        </div>
    );
}