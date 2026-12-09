"use client";

// Grupna prijava na stranici /enrollment: otvorene grupe za kurs (GET /groups/available)
// i prijava u izabranu grupu (POST /enrollments/group).

import Link from "next/link";
import { useState } from "react";
import { useAuth } from "../../hooks/useAuth";
import { useAsync } from "../../hooks/useAsync";
import { ApiError } from "../../lib/api/http";
import { getAvailableGroups, getMyEnrollments, joinGroup, type GroupSummary, type PaymentPlan } from "../../lib/api/groups";
import { dayLabel, formatDate, groupsErrorText, PAYMENT_PLANS, paymentPlanLabel, timeLabel } from "./labels";

async function loadGroups(courseId: string) {
    const [groups, mine] = await Promise.all([getAvailableGroups(courseId), getMyEnrollments()]);
    const existing =
        mine.find((e) => e.courseId === courseId && e.status !== "Cancelled") ?? null;

    return { groups, existing };
}

function joinErrorText(error: unknown) {
    if (error instanceof ApiError && (error.code === "INVALID_ENROLLMENT" || error.code === "CONFLICT")) {
        return "Prijava nije uspela: grupa se možda upravo popunila ili si već prijavljen/a na ovaj kurs. Lista grupa je osvežena.";
    }

    return groupsErrorText(error);
}

function GroupCard({ group, busy, onJoin }: { group: GroupSummary; busy: boolean; onJoin: () => void }) {
    const free = Math.max(group.maxSize - group.memberCount, 0);
    const missing = Math.max(group.minSize - group.memberCount, 0);

    return (
        <li className="flex flex-col rounded-2xl border border-zinc-200 bg-white p-5">
            <p className="text-sm font-semibold text-zinc-900">Termini (svake nedelje)</p>
            <ul className="mt-2 space-y-1 text-sm text-zinc-700">
                {group.slots.map((slot) => (
                    <li key={slot.slotIndex}>
                        {dayLabel(slot.dayOfWeek)} u {timeLabel(slot.time)}
                    </li>
                ))}
            </ul>

            <div className="mt-4 flex flex-wrap gap-2 text-xs font-semibold">
                <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-emerald-700">
                    {free === 1 ? "1 slobodno mesto" : `${free} slobodnih mesta`}
                </span>
                {missing > 0 && (
                    <span className="rounded-full bg-amber-50 px-2.5 py-1 text-amber-800">
                        Još {missing} do početka
                    </span>
                )}
                {group.formationWindowEndsAt && (
                    <span className="rounded-full bg-zinc-100 px-2.5 py-1 text-zinc-600">
                        Prijave do {formatDate(group.formationWindowEndsAt)}
                    </span>
                )}
            </div>

            <button
                type="button"
                disabled={busy || free === 0}
                onClick={onJoin}
                className="mt-5 w-fit rounded-full bg-purple-600 px-5 py-2.5 text-sm font-semibold text-white transition hover:bg-purple-700 disabled:opacity-50"
            >
                Prijavi se u ovu grupu
            </button>
        </li>
    );
}

export default function GroupPicker({ courseId, courseName }: { courseId: string; courseName: string }) {
    const { isAuthenticated, loading: authLoading } = useAuth();
    const data = useAsync(
        () => (isAuthenticated && courseId ? loadGroups(courseId) : Promise.resolve(null)),
        `${courseId}:${isAuthenticated}`
    );
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const [joined, setJoined] = useState(false);
    const [paymentPlan, setPaymentPlan] = useState<PaymentPlan>("Full");

    async function handleJoin(group: GroupSummary) {
        const slots = group.slots.map((s) => `${dayLabel(s.dayOfWeek)} ${timeLabel(s.time)}`).join(", ");
        const plan = paymentPlanLabel(paymentPlan).toLowerCase();
        if (!window.confirm(`Prijaviti se u grupu za ${courseName} (${slots}), plaćanje ${plan}?`)) return;

        setBusy(true);
        setError("");

        try {
            await joinGroup(group.id, paymentPlan);
            setJoined(true);
        } catch (err) {
            setError(joinErrorText(err));
            data.reload();
        } finally {
            setBusy(false);
        }
    }

    if (authLoading) return null;

    if (!isAuthenticated) {
        return (
            <div className="mt-4 rounded-xl border border-dashed border-purple-200 bg-white px-4 py-4 text-sm text-zinc-600">
                <Link href="/login" className="font-semibold text-purple-700 hover:underline">Prijavi se</Link> da vidiš otvorene grupe i termine.
            </div>
        );
    }

    if (joined) {
        return (
            <div role="status" className="mt-4 rounded-2xl border border-emerald-200 bg-emerald-50 px-5 py-4 text-sm leading-6 text-emerald-800">
                <p className="font-semibold">Uspešno si se prijavio/la u grupu! 🎉</p>
                <p className="mt-1">
                    Kad se grupa popuni, javićemo ti se mejlom sa detaljima o uplati i prvom času. Status prijave pratiš u „Moji kursevi”.
                </p>
                <Link href="/my-account" className="mt-3 inline-block font-semibold text-emerald-900 underline">
                    Moji kursevi →
                </Link>
            </div>
        );
    }

    if (data.loading && !data.data) {
        return <p className="mt-4 text-sm text-zinc-500">Učitavanje grupa…</p>;
    }

    if (data.error !== undefined && !data.data) {
        return (
            <div className="mt-4 rounded-xl border border-red-200 bg-red-50 px-4 py-4 text-sm text-red-700">
                {groupsErrorText(data.error)}
                <button type="button" onClick={data.reload} className="ml-2 font-semibold underline">Pokušaj ponovo</button>
            </div>
        );
    }

    const existing = data.data?.existing;
    const groups = data.data?.groups ?? [];

    if (existing) {
        return (
            <div className="mt-4 rounded-xl border border-purple-200 bg-white px-4 py-4 text-sm text-zinc-700">
                Već si prijavljen/a na ovaj kurs.{" "}
                <Link href="/my-account" className="font-semibold text-purple-700 hover:underline">Pogledaj status u „Moji kursevi” →</Link>
            </div>
        );
    }

    return (
        <div className="mt-4">
            {error && (
                <p role="alert" className="mb-4 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
                    {error}
                </p>
            )}

            {groups.length > 0 && (
                <fieldset className="mb-5">
                    <legend className="text-sm font-semibold text-zinc-900">Način plaćanja</legend>
                    <div className="mt-2 grid gap-3 sm:grid-cols-2">
                        {PAYMENT_PLANS.map((option) => {
                            const selected = paymentPlan === option.value;
                            return (
                                <label
                                    key={option.value}
                                    className={`flex cursor-pointer items-start gap-3 rounded-xl border p-3 text-sm transition ${selected ? "border-purple-400 bg-purple-50" : "border-zinc-200 bg-white hover:border-purple-200"}`}
                                >
                                    <input
                                        type="radio"
                                        name="payment-plan"
                                        value={option.value}
                                        checked={selected}
                                        onChange={() => setPaymentPlan(option.value)}
                                        className="mt-1 accent-purple-600"
                                    />
                                    <span>
                                        <span className="block font-semibold text-zinc-900">{option.label}</span>
                                        <span className="block text-zinc-500">{option.hint}</span>
                                    </span>
                                </label>
                            );
                        })}
                    </div>
                    <p className="mt-2 text-xs text-zinc-500">Izbor možeš da promeniš u „Moji kursevi” dok se grupa ne potvrdi.</p>
                </fieldset>
            )}

            {groups.length === 0 ? (
                <div className="rounded-xl border border-dashed border-purple-200 bg-white px-4 py-4 text-sm leading-6 text-zinc-600">
                    Trenutno nema otvorenih grupa za ovaj kurs. Piši nam preko kontakt forme na dnu stranice i javićemo ti se čim otvorimo novu grupu.
                </div>
            ) : (
                <ul className="grid gap-4 sm:grid-cols-2">
                    {groups.map((group) => (
                        <GroupCard key={group.id} group={group} busy={busy} onJoin={() => void handleJoin(group)} />
                    ))}
                </ul>
            )}
        </div>
    );
}
