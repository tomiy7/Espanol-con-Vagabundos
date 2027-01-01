"use client";

import Link from "next/link";
import type { CourseAccessState } from "./useCourseAccess";
import { CheckIcon, LockIcon } from "../../components/icons";
import { formatDate } from "./labels";

const PENDING_TEXT: Record<string, string> = {
    Searching: "Tvoja prijava čeka popunu grupe.",
    Ready: "Tvoja grupa je spremna i uskoro počinje.",
    Frozen: "Tvoj kurs je trenutno pauziran.",
};

export default function CourseAccessBanner({
    state,
    courseId,
    totalLessons,
}: {
    state: CourseAccessState;
    courseId: string;
    totalLessons: number;
}) {
    if (state.kind === "loading" || state.kind === "error") return null;

    if (state.kind === "staff") {
        return (
            <p className="rounded-2xl border border-zinc-200 bg-white px-4 py-3 text-sm text-zinc-600">
                Kao profesor/admin vidiš sve lekcije.
            </p>
        );
    }

    if (state.kind === "active") {
        const unlocked = Math.min(state.unlockedLessons, totalLessons);

        return (
            <p className="flex gap-2 rounded-2xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-800">
                <CheckIcon className="mt-0.5 h-4 w-4 shrink-0" />
                <span>Upisan/a si na ovaj kurs · otključano <strong>{unlocked}</strong> od {totalLessons} lekcija.
                {unlocked < totalLessons && !state.accessUntil && !state.frozen && " Nove lekcije se otključavaju svake nedelje."}
                {state.frozen && " Kurs ti je pauziran: otvorene lekcije ostaju dostupne, a nove se otključavaju kad nastaviš."}
                {state.accessUntil && ` Sadržaj kursa možeš da vidiš do ${formatDate(state.accessUntil)}`}</span>
            </p>
        );
    }

    const box = "flex flex-col gap-3 rounded-2xl border border-purple-200 bg-purple-50 px-4 py-4 text-sm text-zinc-700 sm:flex-row sm:items-center sm:justify-between";
    const button = "w-fit shrink-0 rounded-full bg-purple-600 px-4 py-2 text-sm font-semibold text-white transition hover:bg-purple-700";

    if (state.kind === "guest") {
        return (
            <div className={box}>
                <span className="flex gap-2"><LockIcon className="mt-0.5 h-4 w-4 shrink-0 text-purple-700" /><span>Lekcije su dostupne polaznicima kursa. Prijavi se da vidiš svoj pristup.</span></span>
                <Link href={`/login?next=${encodeURIComponent(`/courses/${courseId}`)}`} className={button}>Prijavi se</Link>
            </div>
        );
    }

    if (state.enrollment) {
        return (
            <div className={box}>
                <span className="flex gap-2">
                    <LockIcon className="mt-0.5 h-4 w-4 shrink-0 text-purple-700" />
                    <span>{PENDING_TEXT[state.enrollment.status] ?? "Tvoja prijava je u obradi."} Lekcije se otvaraju kad grupa počne.</span>
                </span>
                <Link href="/my-account" className={button}>Moji kursevi</Link>
            </div>
        );
    }

    return (
        <div className={box}>
            <span className="flex gap-2"><LockIcon className="mt-0.5 h-4 w-4 shrink-0 text-purple-700" /><span>Lekcije se otvaraju kad se upišeš i tvoja grupa počne.</span></span>
            <Link href={`/enrollment?courseId=${encodeURIComponent(courseId)}`} className={button}>
                Prijavi se na kurs
            </Link>
        </div>
    );
}
