"use client";

import MyCourses from "../../src/features/groups/MyCourses";
import MyInvitations from "../../src/features/groups/MyInvitations";
import MyPayments from "../../src/features/payments/MyPayments";
import { useAsync } from "../../src/hooks/useAsync";
import { getMyPlans } from "../../src/lib/api/payments";
import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "../../src/hooks/useAuth";
import { vagabundoName } from "../../src/lib/vagabundoName";
import { getMe, type MeResponse } from "../../src/lib/api/auth";
import { ApiError } from "../../src/lib/api/http";

export default function MyAccountPage() {
    const router = useRouter();
    const { user: authUser, isAuthenticated, loading: authLoading, logout } = useAuth();
    const [user, setUser] = useState<MeResponse | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState("");
    const hadUser = useRef(false);
    const plans = useAsync(() => (isAuthenticated ? getMyPlans() : Promise.resolve([])), `${isAuthenticated}`);

    useEffect(() => {
        if (authLoading) return;

        if (!isAuthenticated) {
            // Odjava (ovde ili iz menija u header-u) vodi na pocetnu, kao i ranije.
            // Ako korisnik nije bio prijavljen ili mu je token istekao - na prijavu.
            router.push(hadUser.current ? "/" : "/login");
            return;
        }

        let isMounted = true;

        async function getUser() {
            try {
                const data = await getMe();
                if (isMounted) {
                    hadUser.current = true;
                    setUser(data);
                    setLoading(false);
                }
            } catch (err) {
                // 401: token je vec obrisan, efekat iznad preusmerava na /login
                if (!isMounted || (err instanceof ApiError && err.status === 401)) return;

                setError(
                    err instanceof ApiError && err.status === 0
                        ? "Greška pri povezivanju sa serverom."
                        : "Nije moguće učitati podatke o korisniku."
                );
                setLoading(false);
            }
        }

        getUser();
        return () => { isMounted = false; };
    }, [authLoading, isAuthenticated, router]);

    function handleLogout() {
        logout();
        router.push("/");
    }

    if (loading) {
        return <div className="flex flex-1 items-center justify-center py-24 text-zinc-600">Učitavanje tvog naloga...</div>;
    }

    if (error) {
        return (
            <main className="flex flex-1 items-center justify-center px-6 py-24">
                <div className="max-w-md rounded-3xl border border-red-200 bg-red-50 p-8 text-center text-red-700">
                    <p>{error}</p>
                    <button onClick={() => window.location.reload()} className="mt-5 rounded-full bg-white px-5 py-2.5 font-medium shadow-sm">Pokušaj ponovo</button>
                </div>
            </main>
        );
    }

    return (
        <main className="flex-1 bg-mist">
            <section className="bg-sky">
                <div className="mx-auto flex max-w-6xl flex-col gap-6 px-4 py-10 sm:px-6 sm:py-14 md:flex-row md:items-center md:justify-between">
                    <div className="min-w-0">
                        <h1 className="break-words text-3xl font-bold tracking-tight text-zinc-900 sm:text-4xl">Zdravo{authUser ? `, ${vagabundoName(authUser)}` : ""}! 👋</h1>
                        <p className="mt-3 max-w-2xl text-zinc-700">Ovde pratiš svoje kurseve, pozive i uplate.</p>
                    </div>
                    <Link href="/courses" className="inline-flex w-fit items-center justify-center rounded-full bg-zinc-900 px-6 py-3 font-medium text-white transition hover:bg-zinc-700">
                        Pogledaj kurseve
                    </Link>
                </div>
            </section>

            <div className="mx-auto max-w-6xl px-4 py-10 sm:px-6 sm:py-12">
                <MyInvitations />

                <section aria-labelledby="my-courses-heading">
                    <div>
                        <h2 id="my-courses-heading" className="text-2xl font-bold text-zinc-900 sm:text-3xl">Moji kursevi</h2>
                    </div>

                    <MyCourses plans={plans.data ?? []} onChange={plans.reload} />
                </section>

                <MyPayments plans={plans} />

                {user && (
                    <section className="mt-12 rounded-3xl border border-zinc-200 bg-white p-6 sm:p-8">
                        <div className="flex flex-col justify-between gap-5 sm:flex-row sm:items-center">
                            <div className="flex items-center gap-4">
                                <div className="flex h-14 w-14 items-center justify-center rounded-full bg-lavender text-xl font-bold text-zinc-800">
                                    {(user.firstName || user.username || "K").charAt(0).toUpperCase()}
                                </div>
                                <div>
                                    <h2 className="text-xl font-bold text-zinc-900">Moji podaci</h2>
                                    <p className="mt-1 text-sm text-zinc-500">{user.firstName || user.username} {user.lastName || ""}</p>
                                </div>
                            </div>
                            <button onClick={handleLogout} className="w-fit rounded-full border border-zinc-200 px-5 py-2.5 text-sm font-semibold text-zinc-700 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700">
                                Odjavi se
                            </button>
                        </div>

                        <dl className="mt-6 grid gap-x-8 gap-y-5 border-t border-zinc-100 pt-6 sm:grid-cols-2 lg:grid-cols-4">
                            <div>
                                <dt className="text-sm text-zinc-500">Korisničko ime</dt>
                                <dd className="mt-1 font-medium text-zinc-800">{user.username}</dd>
                            </div>
                            <div>
                                <dt className="text-sm text-zinc-500">Email</dt>
                                <dd className="mt-1 break-all font-medium text-zinc-800">{user.email}</dd>
                            </div>
                            {(user.firstName || user.lastName) && (
                                <div>
                                    <dt className="text-sm text-zinc-500">Ime i prezime</dt>
                                    <dd className="mt-1 font-medium text-zinc-800">{user.firstName} {user.lastName}</dd>
                                </div>
                            )}
                            {user.phone && (
                                <div>
                                    <dt className="text-sm text-zinc-500">Telefon</dt>
                                    <dd className="mt-1 font-medium text-zinc-800">{user.phone}</dd>
                                </div>
                            )}
                        </dl>
                    </section>
                )}
            </div>
        </main>
    );
}
