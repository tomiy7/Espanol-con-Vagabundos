"use client";

// Uplate za osoblje (profesor i admin): sta ceka potvrdu, svi planovi placanja,
// zakasnele uplate i planovi za koje treba odluka (placeno, pa otkazano).

import { useState } from "react";
import { Notice, type NoticeMessage } from "../../components/Notice";
import { EmptyState, ErrorState, LoadingState } from "../../components/PanelState";
import { useAsync } from "../../hooks/useAsync";
import { getCourseOptions } from "../../lib/api/courses";
import {
    cancelPayment,
    confirmPayment,
    getOverduePayments,
    getPaymentsAudit,
    getPendingPayments,
    getPlans,
    reissuePayment,
    resolvePlanReview,
    type Payment,
    type PendingPayment,
    type Plan,
} from "../../lib/api/payments";
import { formatDate, formatDateTime, groupTypeLabel, paymentPlanLabel } from "../groups/labels";
import { cancelPaymentErrorText, formatAmount, paymentStatus, paymentsErrorText, paymentTitle } from "./labels";
import GroupHistory from "../groups/GroupHistory";
import { useAuth } from "../../hooks/useAuth";
import { getProfessors } from "../../lib/api/auth";
import SlipButton from "./SlipButton";
import { usePayers, type Payer } from "./usePayers";

const VIEWS = [
    { id: "pending", label: "Na čekanju" },
    { id: "overdue", label: "Zakasnele" },
    { id: "review", label: "Za odluku" },
    { id: "plans", label: "Svi planovi" },
] as const;

type View = (typeof VIEWS)[number]["id"];

const REVIEW_RESOLUTION_MAX = 1000;

const confirmButton =
    "rounded-full bg-lavender px-4 py-2 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50";
const cancelButton =
    "rounded-full border border-zinc-200 px-4 py-2 text-sm font-medium text-zinc-700 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700 disabled:opacity-50";

async function loadPayments() {
    const [pending, plans, overdue] = await Promise.all([getPendingPayments(), getPlans(), getOverduePayments()]);
    return { pending, plans, overdue };
}

function PayerInfo({ payer, loading }: { payer?: Payer; loading: boolean }) {
    return (
        <>
            <p className="break-words font-semibold text-zinc-900">{payer?.name ?? (loading ? "Učitavanje..." : "Polaznik (ime nije dostupno)")}</p>
            {payer && (payer.email || payer.phone) && (
                <p className="mt-0.5 wrap-anywhere text-sm text-zinc-500">{[payer.email, payer.phone].filter(Boolean).join(" · ")}</p>
            )}
        </>
    );
}

function ReviewForm({ plan, busy, onResolve }: { plan: Plan; busy: boolean; onResolve: (text: string) => void }) {
    const [text, setText] = useState("");

    return (
        <form
            onSubmit={(event) => { event.preventDefault(); if (text.trim()) onResolve(text.trim()); }}
            className="mt-4 rounded-2xl border border-amber-200 bg-amber-50 p-4"
        >
            <label htmlFor={`review-${plan.id}`} className="block text-sm font-medium text-amber-900">
                Plaćeno je {formatAmount(plan.paid, plan.currency)}, a upis je otkazan ili se plan promenio. Upiši odluku:
            </label>
            <textarea
                id={`review-${plan.id}`}
                value={text}
                maxLength={REVIEW_RESOLUTION_MAX}
                onChange={(event) => setText(event.target.value)}
                rows={2}
                placeholder="npr. Novac vraćen, ili preneto u novu grupu"
                className="mt-2 w-full rounded-xl border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100"
            />
            <button type="submit" disabled={busy || !text.trim()} className={`mt-2 ${confirmButton}`}>Sačuvaj odluku</button>
        </form>
    );
}

export default function StaffPayments() {
    const [view, setView] = useState<View>("pending");
    const data = useAsync(loadPayments);
    const courses = useAsync(getCourseOptions);
    const professors = useAsync(getProfessors);
    const { user } = useAuth();
    const plans = data.data?.plans ?? [];
    const payers = usePayers(plans.map((plan) => plan.groupId));
    const [busyId, setBusyId] = useState<string | null>(null);
    const [notice, setNotice] = useState<NoticeMessage | null>(null);

    const details = new Map(plans.flatMap((plan) => plan.payments.map((p) => [p.id, { payment: p, plan }] as const)));
    const pending = data.data?.pending ?? [];
    const overdue = data.data?.overdue ?? [];
    const shownPlans = plans.filter((plan) => view !== "review" || plan.needsReview);
    const counts: Record<View, number> = {
        pending: pending.length,
        overdue: overdue.length,
        review: plans.filter((plan) => plan.needsReview).length,
        plans: plans.length,
    };

    function courseName(id: string | null) {
        return courses.data?.find((course) => course.id === id)?.name ?? (courses.loading ? "..." : "Nepoznat kurs");
    }

    async function run(id: string, action: () => Promise<unknown>, success: string, describeError: (error: unknown) => string) {
        setBusyId(id);
        setNotice(null);

        try {
            await action();
            setNotice({ type: "success", text: success });
        } catch (error) {
            setNotice({ type: "error", text: describeError(error) });
        } finally {
            setBusyId(null);
            data.reload();
        }
    }

    function describe(payment: PendingPayment | Payment) {
        return `${payers.data?.get(payment.userId)?.name ?? "polaznik"}, ${formatAmount(payment.amount, payment.currency)}, poziv na broj ${payment.referenceNumber}`;
    }

    function handleConfirm(payment: PendingPayment | Payment) {
        const wasCancelled = "status" in payment && payment.status === "Cancelled";
        const question = wasCancelled
            ? `Ova uplatnica je poništena (${describe(payment)}). Potvrditi da je novac ipak stigao? Plan ide u „Za odluku”.`
            : `Potvrditi uplatu (${describe(payment)})? Proveri prvo da je novac stigao na račun.`;
        if (!window.confirm(question)) return;

        void run(payment.id, () => confirmPayment(payment.id), `Uplata potvrđena: ${describe(payment)}.`, paymentsErrorText);
    }

    function handleCancel(payment: PendingPayment | Payment) {
        if (!window.confirm(`Otkazati uplatu (${describe(payment)})?`)) return;

        void run(payment.id, () => cancelPayment(payment.id), `Uplata otkazana: ${describe(payment)}.`, cancelPaymentErrorText);
    }

    function handleReissue(payment: { id: string; referenceNumber: string }) {
        if (!window.confirm(`Ponovo izdati uplatnicu ${payment.referenceNumber}? Polaznik dobija nov poziv na broj, a stara više ne važi.`)) return;

        void run(payment.id, () => reissuePayment(payment.id), "Nova uplatnica je izdata.", paymentsErrorText);
    }

    /** Ponovo se izdaje samo poslednja, neplacena uplatnica te rate. */
    function canReissue(plan: Plan, payment: Payment) {
        const sameInstallment = plan.payments.filter((p) => p.installmentNumber === payment.installmentNumber);

        return (
            plan.status === "Issued" &&
            !(plan.total !== null && plan.paid >= plan.total) &&
            plan.payments.some((p) => p.installmentNumber === payment.installmentNumber) &&
            sameInstallment.every((p) => p.status !== "Completed" && p.createdAt <= payment.createdAt) &&
            (payment.status === "Cancelled" || payment.isOverdue)
        );
    }

    function showSlipError(error: unknown) {
        setNotice({ type: "error", text: paymentsErrorText(error) });
    }

    function actions(payment: PendingPayment | Payment, status: Payment["status"]) {
        if (status === "Completed") return null;

        return (
            <div className="flex flex-wrap gap-2">
                {status === "Pending" && (
                    <button type="button" disabled={busyId !== null} onClick={() => handleCancel(payment)} className={cancelButton}>
                        Otkaži
                    </button>
                )}
                <button
                    type="button"
                    disabled={busyId !== null}
                    onClick={() => handleConfirm(payment)}
                    className={status === "Pending" ? confirmButton : "text-sm font-medium text-zinc-500 underline disabled:opacity-50"}
                >
                    {busyId === payment.id ? "Čuvam..." : status === "Pending" ? "Potvrdi uplatu" : "Novac je ipak stigao"}
                </button>
            </div>
        );
    }

    return (
        <section aria-labelledby="payments-heading">
            <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
                <div>
                    <h2 id="payments-heading" className="text-2xl font-bold text-zinc-900">Uplate</h2>
                    <p className="mt-1 text-sm text-zinc-600">
                        Kad novac stigne na račun, potvrdi uplatu. Lekcije se otvaraju kad se grupa pokrene, ne uplatom.
                    </p>
                </div>

                <button
                    type="button"
                    onClick={() => { setNotice(null); data.reload(); }}
                    className="rounded-full border border-zinc-200 bg-white px-4 py-2 text-sm font-medium text-zinc-700 transition hover:bg-zinc-50"
                >
                    Osveži
                </button>
            </div>

            <div role="group" aria-label="Prikaz uplata" className="mb-5 flex flex-wrap gap-2">
                {VIEWS.map((item) => (
                    <button
                        key={item.id}
                        type="button"
                        aria-pressed={view === item.id}
                        onClick={() => setView(item.id)}
                        className={`rounded-full px-4 py-2 text-sm font-semibold transition ${
                            view === item.id ? "bg-zinc-900 text-white" : "border border-zinc-200 bg-white text-zinc-700 hover:bg-zinc-50"
                        }`}
                    >
                        {item.label}{data.data ? ` (${counts[item.id]})` : ""}
                    </button>
                ))}
            </div>

            <Notice message={notice} className="mb-5" />

            {!data.data && data.loading ? (
                <LoadingState text="Učitavanje uplata..." />
            ) : !data.data ? (
                <ErrorState error={data.error} serviceName="Servis za plaćanje" onRetry={data.reload} />
            ) : view === "pending" ? (
                pending.length === 0 ? (
                    <EmptyState>Nema uplata na čekanju.</EmptyState>
                ) : (
                    <ul className="flex flex-col gap-3">
                        {pending.map((payment) => {
                            const detail = details.get(payment.id);

                            return (
                                <li
                                    key={payment.id}
                                    className="flex flex-col gap-4 rounded-2xl border border-zinc-200 bg-white p-5 sm:flex-row sm:items-center sm:justify-between"
                                >
                                    <div className="min-w-0">
                                        <PayerInfo payer={payers.data?.get(payment.userId)} loading={payers.loading} />
                                        <p className="mt-2 text-sm text-zinc-700">
                                            {payment.productType === "Ebook" ? "E-knjiga: " : "Kurs: "}
                                            {courseName(payment.courseId)}
                                            {detail?.plan.kind === "Installments" && ` · ${detail.payment.installmentNumber}. rata`}
                                        </p>
                                        <p className="mt-1 text-xs text-zinc-500">
                                            Poziv na broj{" "}
                                            <span className="font-semibold tabular-nums text-zinc-800">{payment.referenceNumber}</span>
                                            {" · "}
                                            {detail?.payment.dueAt ? `rok ${formatDate(detail.payment.dueAt)}` : formatDateTime(payment.createdAt)}
                                            {detail?.payment.isOverdue && <span className="ml-2 font-semibold text-red-700">rok je prošao</span>}
                                        </p>
                                    </div>

                                    <div className="flex shrink-0 flex-col items-start gap-3 sm:items-end">
                                        <p className="text-lg font-bold tabular-nums text-zinc-900">{formatAmount(payment.amount, payment.currency)}</p>
                                        {actions(payment, "Pending")}
                                    </div>
                                </li>
                            );
                        })}
                    </ul>
                )
            ) : view === "overdue" ? (
                overdue.length === 0 ? (
                    <EmptyState>Nema zakasnelih uplata.</EmptyState>
                ) : (
                    <ul className="flex flex-col gap-3">
                        {overdue.map((p) => (
                            <li key={p.paymentId} className="flex flex-col gap-4 rounded-2xl border border-zinc-200 bg-white p-5 sm:flex-row sm:items-center sm:justify-between">
                                <div className="min-w-0">
                                    <p className="break-words font-semibold text-zinc-900">{p.fullName ?? "Polaznik (ime nije dostupno)"}</p>
                                    <p className="mt-0.5 flex flex-wrap gap-x-3 text-sm wrap-anywhere">
                                        {p.phone && <a href={`tel:${p.phone}`} className="text-purple-700 hover:underline">{p.phone}</a>}
                                        {p.email && <a href={`mailto:${p.email}`} className="text-zinc-500 hover:underline">{p.email}</a>}
                                    </p>
                                    <p className="mt-2 text-sm text-zinc-700">
                                        {courseName(p.courseId)} · <span className="font-semibold text-red-700">kasni {p.daysOverdue} dana</span>
                                    </p>
                                    <p className="mt-1 text-xs text-zinc-500">
                                        Rok {formatDate(p.dueAt)} · poziv na broj <span className="tabular-nums">{p.referenceNumber}</span>
                                        {p.reminderSentAt && ` · podsetnik poslat ${formatDate(p.reminderSentAt)}`}
                                    </p>
                                </div>
                                <div className="flex shrink-0 flex-col items-start gap-3 sm:items-end">
                                    <p className="text-lg font-bold tabular-nums text-zinc-900">{formatAmount(p.amount, p.currency)}</p>
                                    <div className="flex flex-wrap gap-2">
                                        <button type="button" disabled={busyId !== null} onClick={() => handleReissue({ id: p.paymentId, referenceNumber: p.referenceNumber })} className={cancelButton}>
                                            Izdaj ponovo
                                        </button>
                                        {details.get(p.paymentId) && (
                                            <button type="button" disabled={busyId !== null} onClick={() => handleConfirm(details.get(p.paymentId)!.payment)} className={confirmButton}>
                                                Potvrdi uplatu
                                            </button>
                                        )}
                                    </div>
                                </div>
                            </li>
                        ))}
                    </ul>
                )
            ) : shownPlans.length === 0 ? (
                <EmptyState>
                    {view === "review" ? "Nema planova koji čekaju odluku." : "Još nema planova plaćanja."}
                </EmptyState>
            ) : (
                <ul className="flex flex-col gap-4">
                    {shownPlans.map((plan) => (
                        <li key={plan.id} className="rounded-2xl border border-zinc-200 bg-white p-5">
                            <div className="flex flex-wrap items-start justify-between gap-3">
                                <div className="min-w-0">
                                    <PayerInfo payer={payers.data?.get(plan.userId)} loading={payers.loading} />
                                    <p className="mt-2 text-sm text-zinc-700">
                                        {courseName(plan.courseId)} · {groupTypeLabel(plan.enrollmentType).toLowerCase()} · {paymentPlanLabel(plan.kind).toLowerCase()}
                                    </p>
                                </div>
                                <p className="text-sm text-zinc-600">
                                    {plan.status === "AwaitingPrice" ? (
                                        <span className="font-semibold text-amber-800">Cena kursa nije uneta</span>
                                    ) : (
                                        <>Plaćeno {formatAmount(plan.paid, plan.currency)} od {formatAmount(plan.total ?? 0, plan.currency)}</>
                                    )}
                                    {plan.status === "Cancelled" && <span className="ml-2 font-semibold text-zinc-500">otkazan</span>}
                                </p>
                            </div>

                            {plan.payments.length > 0 && (
                                <ul className="mt-4 divide-y divide-zinc-100 border-t border-zinc-100">
                                    {plan.payments.map((payment) => {
                                        const status = paymentStatus(payment);

                                        return (
                                            <li key={payment.id} className="flex flex-col gap-3 py-3 sm:flex-row sm:items-center sm:justify-between">
                                                <div className="min-w-0 text-sm">
                                                    <p className="flex flex-wrap items-center gap-2 font-medium text-zinc-900">
                                                        {paymentTitle(payment, plan)} · {formatAmount(payment.amount, payment.currency)}
                                                        <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${status.style}`}>{status.label}</span>
                                                    </p>
                                                    <p className="mt-1 text-xs text-zinc-500">
                                                        {payment.dueAt && `Rok ${formatDate(payment.dueAt)} · `}poziv na broj{" "}
                                                        <span className="tabular-nums">{payment.referenceNumber}</span>
                                                    </p>
                                                </div>
                                                <div className="flex flex-wrap items-center gap-2">
                                                    {payment.status === "Pending" && (
                                                        <SlipButton paymentId={payment.id} referenceNumber={payment.referenceNumber} onError={showSlipError} />
                                                    )}
                                                    {canReissue(plan, payment) && (
                                                        <button type="button" disabled={busyId !== null} onClick={() => handleReissue(payment)} className={confirmButton}>
                                                            Izdaj ponovo
                                                        </button>
                                                    )}
                                                    {actions(payment, payment.status)}
                                                </div>
                                            </li>
                                        );
                                    })}
                                </ul>
                            )}

                            {plan.needsReview && (
                                <ReviewForm
                                    plan={plan}
                                    busy={busyId !== null}
                                    onResolve={(text) =>
                                        void run(plan.id, () => resolvePlanReview(plan.id, text), "Odluka je sačuvana.", paymentsErrorText)
                                    }
                                />
                            )}
                            <GroupHistory
                                entityId={plan.id}
                                load={getPaymentsAudit}
                                className="mt-4 border-t border-zinc-100 pt-4"
                                actorName={(id) =>
                                    id === user?.id
                                        ? "ti"
                                        : professors.data?.find((p) => p.id === id)?.fullName ?? (id === plan.userId ? "polaznik" : "administrator")
                                }
                            />
                            {!plan.needsReview && plan.reviewResolution && (
                                <p className="mt-3 break-words text-sm text-zinc-600">Odluka: {plan.reviewResolution}</p>
                            )}
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}
