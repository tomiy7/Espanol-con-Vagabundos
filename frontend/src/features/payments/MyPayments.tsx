"use client";

// "Moje uplate" na strani Moj nalog: planovi za kurseve i kupljene e-knjige.

import { useEffect, useState } from "react";
import { Notice, type NoticeMessage } from "../../components/Notice";
import { ErrorState, LoadingState } from "../../components/PanelState";
import { useAsync } from "../../hooks/useAsync";
import { getCourseOptions } from "../../lib/api/courses";
import { cancelPayment, changePlanKind, getMyPayments, type Payment, type Plan } from "../../lib/api/payments";
import { formatDate, paymentPlanLabel } from "../groups/labels";
import { cancelPaymentErrorText, formatAmount, paymentStatus, paymentsErrorText, paymentTitle } from "./labels";
import EbookDownload from "./EbookDownload";
import SlipButton from "./SlipButton";

function PaymentRow({
    payment,
    plan,
    busy,
    onCancel,
    onError,
}: {
    payment: Payment;
    plan?: Plan;
    busy: boolean;
    onCancel?: () => void;
    onError: (error: unknown) => void;
}) {
    const status = paymentStatus(payment);

    return (
        <li className="flex flex-col gap-3 py-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0">
                <p className="flex flex-wrap items-center gap-2 font-medium text-zinc-900">
                    {paymentTitle(payment, plan)}
                    <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${status.style}`}>{status.label}</span>
                </p>
                <p className="mt-1 text-sm text-zinc-500">
                    {payment.status === "Completed" && payment.confirmedAt
                        ? `Potvrđeno ${formatDate(payment.confirmedAt)}`
                        : payment.dueAt
                          ? `Rok: ${formatDate(payment.dueAt)}`
                          : `Napravljeno ${formatDate(payment.createdAt)}`}
                    {" · "}poziv na broj <span className="tabular-nums">{payment.referenceNumber}</span>
                </p>
            </div>
            <div className="flex flex-wrap items-center gap-3">
                <span className="font-semibold tabular-nums text-zinc-900">{formatAmount(payment.amount, payment.currency)}</span>
                {payment.status === "Pending" && (
                    <SlipButton paymentId={payment.id} referenceNumber={payment.referenceNumber} onError={onError} />
                )}
                {onCancel && (
                    <button
                        type="button"
                        disabled={busy}
                        onClick={onCancel}
                        className="rounded-full border border-zinc-200 px-4 py-2 text-sm font-medium text-zinc-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700 disabled:opacity-50"
                    >
                        Otkaži
                    </button>
                )}
            </div>
        </li>
    );
}

export default function MyPayments({
    plans,
}: {
    plans: { data: Plan[] | undefined; error: unknown; loading: boolean; reload: () => void };
}) {
    const payments = useAsync(getMyPayments);
    // Nazivi su dodatak: bez njih uplate i dalje rade.
    const courses = useAsync(getCourseOptions);
    const [busy, setBusy] = useState(false);
    const [notice, setNotice] = useState<NoticeMessage | null>(null);

    const ebooks = (payments.data ?? []).filter((p) => p.productType === "Ebook" && p.status !== "Cancelled");
    // Uplate kursa iz vremena pre planova (nemaju plan).
    const older = (payments.data ?? []).filter((p) => p.productType === "Course" && !p.planId && p.status !== "Cancelled");
    const shownPlans = (plans.data ?? []).filter((p) => p.status !== "Cancelled" || p.paid > 0);

    const error = plans.error ?? payments.error;
    const loaded = Boolean(plans.data && payments.data);

    // Sekcija se pojavi tek posle ucitavanja naloga, pa link /my-account#uplate skrolujemo sami.
    useEffect(() => {
        if (loaded && window.location.hash === "#uplate") document.getElementById("uplate")?.scrollIntoView();
    }, [loaded]);

    function courseName(id: string | null) {
        return courses.data?.find((course) => course.id === id)?.name ?? "Kurs španskog";
    }

    function reload() {
        plans.reload();
        payments.reload();
    }

    function showError(text: string) {
        setNotice({ type: "error", text });
    }

    async function run(action: () => Promise<unknown>, success: string, describeError: (error: unknown) => string) {
        setBusy(true);
        setNotice(null);

        try {
            await action();
            setNotice({ type: "success", text: success });
        } catch (err) {
            showError(describeError(err));
        } finally {
            setBusy(false);
            reload();
        }
    }

    function handleKind(plan: Plan) {
        const kind = plan.kind === "Full" ? "Installments" : "Full";
        const label = paymentPlanLabel(kind).toLowerCase();
        if (!window.confirm(`Promeniti način plaćanja na „${label}”? Dobijaš nove uplatnice, a stare više ne važe.`)) return;

        void run(() => changePlanKind(plan.id, kind), `Način plaćanja je sada: ${label}.`, paymentsErrorText);
    }

    function handleCancel(payment: Payment) {
        if (!window.confirm("Otkazati kupovinu e-knjige?")) return;

        void run(() => cancelPayment(payment.id), "Kupovina je otkazana.", cancelPaymentErrorText);
    }

    return (
        <section id="uplate" aria-labelledby="my-payments-heading" className="mt-12 scroll-mt-24">
            <h2 id="my-payments-heading" className="text-2xl font-bold text-zinc-900 sm:text-3xl">Moje uplate</h2>

            <div className="mt-6 flex flex-col gap-4">
                <Notice message={notice} />

                {!loaded && error !== undefined ? (
                    <ErrorState error={error} serviceName="Servis za plaćanje" onRetry={reload} />
                ) : !loaded ? (
                    <LoadingState text="Učitavanje uplata..." />
                ) : shownPlans.length + ebooks.length + older.length === 0 ? (
                    <p className="rounded-3xl border border-dashed border-zinc-300 bg-white px-6 py-8 text-center text-sm leading-6 text-zinc-600">
                        Još nemaš uplata. Uplatnica za kurs se pojavi ovde kad grupa dobije datum prvog časa.
                    </p>
                ) : (
                    <>
                        {shownPlans.map((plan) => {
                            const visible = plan.payments.filter((p) => p.status !== "Cancelled");
                            const canChange =
                                plan.status === "Issued" && plan.paid === 0 && visible.some((p) => p.status === "Pending");

                            return (
                                <article key={plan.id} className="rounded-3xl border border-zinc-200 bg-white p-5 sm:p-6">
                                    <div className="flex flex-wrap items-start justify-between gap-3">
                                        <div className="min-w-0">
                                            <h3 className="break-words text-lg font-semibold text-zinc-900">{courseName(plan.courseId)}</h3>
                                            <p className="mt-1 text-sm text-zinc-600">
                                                Plaćanje: <span className="font-semibold text-zinc-900">{paymentPlanLabel(plan.kind).toLowerCase()}</span>
                                                {canChange && (
                                                    <button
                                                        type="button"
                                                        disabled={busy}
                                                        onClick={() => handleKind(plan)}
                                                        className="ml-2 font-semibold text-purple-700 underline disabled:opacity-50"
                                                    >
                                                        Promeni na „{paymentPlanLabel(plan.kind === "Full" ? "Installments" : "Full").toLowerCase()}”
                                                    </button>
                                                )}
                                            </p>
                                        </div>
                                        {plan.total !== null && (
                                            <p className="text-right text-sm text-zinc-500">
                                                Plaćeno {formatAmount(plan.paid, plan.currency)} od{" "}
                                                <span className="font-semibold text-zinc-900">{formatAmount(plan.total, plan.currency)}</span>
                                                {plan.discount > 0 && plan.listPrice !== null && (
                                                    <span className="block">
                                                        Redovna cena {formatAmount(plan.listPrice, plan.currency)}, popust {formatAmount(plan.discount, plan.currency)}
                                                    </span>
                                                )}
                                            </p>
                                        )}
                                    </div>

                                    {plan.status === "AwaitingPrice" && (
                                        <p className="mt-4 text-sm text-zinc-600">Uplatnica se priprema i pojaviće se ovde.</p>
                                    )}
                                    {plan.status === "Cancelled" && (
                                        <p className="mt-4 text-sm text-zinc-600">
                                            Upis je otkazan. Za već uplaćen novac javi se školi preko kontakt forme.
                                        </p>
                                    )}

                                    {visible.length > 0 && (
                                        <ul className="mt-4 divide-y divide-zinc-100 border-t border-zinc-100">
                                            {visible.map((payment) => (
                                                <PaymentRow
                                                    key={payment.id}
                                                    payment={payment}
                                                    plan={plan}
                                                    busy={busy}
                                                    onError={(err) => showError(paymentsErrorText(err))}
                                                />
                                            ))}
                                        </ul>
                                    )}
                                    {plan.paid > 0 && plan.status === "Issued" && <EbookDownload courseId={plan.courseId} className="mt-4" />}
                                </article>
                            );
                        })}

                        {[...ebooks, ...older].map((payment) => (
                            <article key={payment.id} className="rounded-3xl border border-zinc-200 bg-white px-5 pt-5 sm:px-6">
                                <h3 className="break-words text-lg font-semibold text-zinc-900">{courseName(payment.courseId)}</h3>
                                <ul>
                                    <PaymentRow
                                        payment={payment}
                                        busy={busy}
                                        onCancel={
                                            payment.productType === "Ebook" && payment.status === "Pending"
                                                ? () => handleCancel(payment)
                                                : undefined
                                        }
                                        onError={(err) => showError(paymentsErrorText(err))}
                                    />
                                </ul>
                                {payment.productType === "Ebook" && payment.status === "Completed" && payment.courseId && (
                                    <EbookDownload courseId={payment.courseId} className="pb-5" />
                                )}
                            </article>
                        ))}
                    </>
                )}
            </div>
        </section>
    );
}
