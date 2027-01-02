"use client";

// Akcije za osoblje: unos, prekid i ponistavanje. Izmene nema: prekini, pa unesi novu.

import { useState } from "react";
import { Notice, type NoticeMessage } from "../../components/Notice";
import { EmptyState, ErrorState, LoadingState } from "../../components/PanelState";
import { useAsync } from "../../hooks/useAsync";
import { getCourseOptions } from "../../lib/api/courses";
import { createPromotion, getPromotions, stopPromotion, type PriceType, type Promotion } from "../../lib/api/promotions";
import { formatDate } from "../groups/labels";
import { lastPromotionDay, paymentsErrorText } from "./labels";

const TYPES: { value: PriceType; label: string }[] = [
    { value: "Group", label: "Grupno" },
    { value: "Pair", label: "U paru" },
    { value: "Individual", label: "Individualno" },
    { value: "Ebook", label: "E-knjiga" },
];

const STATUS = {
    Scheduled: { label: "Zakazana", style: "bg-amber-50 text-amber-800" },
    Active: { label: "Aktivna", style: "bg-emerald-50 text-emerald-700" },
    Ended: { label: "Završena", style: "bg-zinc-100 text-zinc-500" },
};

const inputClass =
    "mt-1.5 w-full rounded-xl border border-zinc-200 bg-white px-3 py-2.5 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100";
const buttonClass =
    "rounded-full border border-zinc-200 px-4 py-2 text-sm font-medium text-zinc-700 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700 disabled:opacity-50";

/** Ponoc po lokalnom vremenu na dan iz <input type="date">, pomerena za days. */
function localMidnight(value: string, days = 0) {
    const [year, month, day] = value.split("-").map(Number);
    return new Date(year, month - 1, day + days);
}

export default function StaffPromotions() {
    const promotions = useAsync(getPromotions);
    const courses = useAsync(getCourseOptions);
    const [busy, setBusy] = useState(false);
    const [notice, setNotice] = useState<NoticeMessage | null>(null);

    async function run(action: () => Promise<unknown>, success: string) {
        setBusy(true);
        setNotice(null);

        try {
            await action();
            setNotice({ type: "success", text: success });
            return true;
        } catch (error) {
            setNotice({ type: "error", text: paymentsErrorText(error) });
            return false;
        } finally {
            setBusy(false);
            promotions.reload();
        }
    }

    async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const form = event.currentTarget;
        const data = new FormData(form);
        const text = (name: string) => String(data.get(name) ?? "").trim();
        const startsAt = text("startsAt") ? localMidnight(text("startsAt")) : null;
        // Poslednji dan je ukljucen, a server kraj racuna bez njega.
        const endsAt = localMidnight(text("endsAt"), 1);

        if (endsAt <= new Date() || (startsAt && endsAt <= startsAt)) {
            setNotice({ type: "error", text: "Poslednji dan akcije mora biti danas ili kasnije, i posle početka." });
            return;
        }

        const saved = await run(
            () =>
                createPromotion({
                    name: text("name"),
                    percent: Number(text("percent")),
                    courseId: text("courseId") || null,
                    type: (text("type") || null) as PriceType | null,
                    startsAt: startsAt?.toISOString() ?? null,
                    endsAt: endsAt.toISOString(),
                }),
            "Akcija je uneta."
        );
        if (saved) form.reset();
    }

    function handleStop(promotion: Promotion, action: "end" | "void") {
        const question =
            action === "end"
                ? `Prekinuti akciju „${promotion.name}”? Ko se već upisao, zadržava popust.`
                : `Poništiti akciju „${promotion.name}”? Ko još nema uplatnicu, gubi popust. Koristi samo ako je pogrešno uneta.`;
        if (!window.confirm(question)) return;

        void run(() => stopPromotion(promotion.id, action), action === "end" ? "Akcija je prekinuta." : "Akcija je poništena.");
    }

    return (
        <section aria-labelledby="promotions-heading">
            <h2 id="promotions-heading" className="text-2xl font-bold text-zinc-900">Akcije</h2>
            <p className="mb-6 mt-1 text-sm text-zinc-600">Popust važi za sve koji se upišu dok akcija traje, i kad uplatnicu dobiju kasnije.</p>

            <form onSubmit={(event) => void handleSubmit(event)} className="mb-6 rounded-3xl border border-zinc-200 bg-white p-6 sm:p-8">
                <h3 className="text-lg font-semibold text-zinc-900">Nova akcija</h3>
                <div className="mt-4 grid gap-4 text-sm font-medium text-zinc-700 sm:grid-cols-2 lg:grid-cols-3">
                    <label>Naziv<input name="name" required maxLength={100} placeholder="npr. Novogodišnja akcija" className={inputClass} /></label>
                    <label>Popust (%)<input name="percent" type="number" required min={1} max={90} step={1} className={inputClass} /></label>
                    <label>
                        Kurs
                        <select name="courseId" className={inputClass}>
                            <option value="">Svi kursevi</option>
                            {courses.data?.map((course) => <option key={course.id} value={course.id}>{course.name}</option>)}
                        </select>
                    </label>
                    <label>
                        Važi za
                        <select name="type" className={inputClass}>
                            <option value="">Sve</option>
                            {TYPES.map((type) => <option key={type.value} value={type.value}>{type.label}</option>)}
                        </select>
                    </label>
                    <label>Prvi dan (prazno: odmah)<input name="startsAt" type="date" className={inputClass} /></label>
                    <label>Poslednji dan<input name="endsAt" type="date" required className={inputClass} /></label>
                </div>
                <button type="submit" disabled={busy} className="mt-5 rounded-full bg-lavender px-5 py-2.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50">
                    Sačuvaj akciju
                </button>
            </form>

            <Notice message={notice} className="mb-5" />

            {!promotions.data && promotions.loading ? (
                <LoadingState text="Učitavanje akcija..." />
            ) : !promotions.data ? (
                <ErrorState error={promotions.error} serviceName="Servis za plaćanje" onRetry={promotions.reload} />
            ) : promotions.data.length === 0 ? (
                <EmptyState>Još nema akcija.</EmptyState>
            ) : (
                <ul className="flex flex-col gap-3">
                    {promotions.data.map((promotion) => {
                        const status = STATUS[promotion.status];

                        return (
                            <li key={promotion.id} className="flex flex-col gap-4 rounded-2xl border border-zinc-200 bg-white p-5 sm:flex-row sm:items-center sm:justify-between">
                                <div className="min-w-0">
                                    <p className="flex flex-wrap items-center gap-2 wrap-anywhere font-semibold text-zinc-900">
                                        {promotion.name} · {promotion.percent}%
                                        {status && <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${status.style}`}>{status.label}</span>}
                                    </p>
                                    <p className="mt-1 text-sm text-zinc-600">
                                        {promotion.courseId ? courses.data?.find((c) => c.id === promotion.courseId)?.name ?? "Kurs" : "Svi kursevi"}
                                        {" · "}
                                        {TYPES.find((t) => t.value === promotion.type)?.label.toLowerCase() ?? "sve"}
                                        {" · "}
                                        {formatDate(promotion.startsAt)} do {lastPromotionDay(promotion.endsAt)}
                                    </p>
                                </div>
                                <div className="flex shrink-0 flex-wrap gap-2">
                                    {promotion.status !== "Ended" && (
                                        <button type="button" disabled={busy} onClick={() => handleStop(promotion, "end")} className={buttonClass}>Prekini</button>
                                    )}
                                    <button type="button" disabled={busy} onClick={() => handleStop(promotion, "void")} className={buttonClass}>Poništi</button>
                                </div>
                            </li>
                        );
                    })}
                </ul>
            )}
        </section>
    );
}
