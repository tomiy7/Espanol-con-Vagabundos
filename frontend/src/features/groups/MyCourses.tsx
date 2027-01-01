"use client";

// "Moji kursevi" na stranici Moj nalog: upisi iz Groups servisa (GET /enrollments/mine).

import Link from "next/link";
import { useState } from "react";
import { useAsync } from "../../hooks/useAsync";
import { ErrorState, LoadingState } from "../../components/PanelState";
import { cancelEnrollment, changePaymentPlan, getMyEnrollments, type MyEnrollment, type PaymentPlan } from "../../lib/api/groups";
import type { Plan } from "../../lib/api/payments";
import { formatDate, groupTypeLabel, groupsErrorText, paymentPlanLabel } from "./labels";

type StatusInfo = { label: string; hint: string; style: string };

function statusInfo(enrollment: MyEnrollment): StatusInfo {
    switch (enrollment.status) {
        case "Searching":
            return {
                label:
                    enrollment.type === "Pair"
                        ? "Čeka partnera"
                        : enrollment.type === "Individual"
                          ? "Čeka profesora"
                          : "Čeka popunu grupe",
                hint:
                    enrollment.type === "Pair"
                        ? "Kad tvoj partner prihvati poziv, krećemo sa dogovorom termina."
                        : "Javićemo ti se mejlom čim se grupa popuni.",
                style: "bg-amber-50 text-amber-800",
            };
        case "Ready":
            return {
                label: "Čeka početak",
                hint: "Grupa je spremna, profesor potvrđuje termine. Mejlom ćeš dobiti datum prvog časa.",
                style: "bg-purple-50 text-purple-700",
            };
        case "Active":
            return {
                label: "U toku",
                hint: "Lekcije se otključavaju po tri nedeljno od početka grupe.",
                style: "bg-emerald-50 text-emerald-700",
            };
        case "Frozen":
            return {
                label: "Pauziran",
                hint: "Kurs je privremeno zamrznut. Već otvorene lekcije možeš da gledaš, nove se otključavaju kad nastaviš.",
                style: "bg-sky-50 text-sky-700",
            };
        case "Completed":
            return { label: "Završen", hint: "Bravo! Kurs je uspešno završen.", style: "bg-zinc-100 text-zinc-700" };
        case "Cancelled":
            return { label: "Otkazan", hint: "", style: "bg-zinc-100 text-zinc-500" };
        default:
            return { label: "Nepoznato", hint: "", style: "bg-zinc-100 text-zinc-500" };
    }
}

// Pre pocetka kursa ucenik sam otkazuje; posle toga ide preko skole.
const SELF_CANCELLABLE = new Set(["Searching", "Ready"]);

function EnrollmentCard({
    enrollment,
    plan,
    busy,
    onCancel,
    onChangePlan,
}: {
    enrollment: MyEnrollment;
    /** Postoji tek kad je grupa potvrdjena; od tada se uplate vode u "Moje uplate". */
    plan?: Plan;
    busy: boolean;
    onCancel?: () => void;
    /** Samo pre potvrde grupe (backend vraca 400 posle toga). */
    onChangePlan?: (plan: PaymentPlan) => void;
}) {
    const info = statusInfo(enrollment);

    return (
        <li className="flex h-full flex-col rounded-3xl border border-zinc-200 bg-white p-5 sm:p-6">
            <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                    <p className="text-sm font-medium text-purple-700">
                        {groupTypeLabel(enrollment.type)}
                    </p>
                    <h3 className="mt-1 text-lg font-semibold text-zinc-900">{enrollment.courseName ?? "Kurs"}</h3>
                </div>
                <span className={`shrink-0 rounded-full px-3 py-1 text-xs font-semibold ${info.style}`}>{info.label}</span>
            </div>

            {info.hint && <p className="mt-3 text-sm leading-6 text-zinc-600">{info.hint}</p>}

            <p className="mt-3 text-sm text-zinc-600">
                Plaćanje: <span className="font-semibold text-zinc-900">{paymentPlanLabel(plan?.kind ?? enrollment.paymentPlan)}</span>
                {plan && (
                    <a href="#uplate" className="ml-2 font-semibold text-purple-700 underline">Moje uplate</a>
                )}
                {!plan && onChangePlan && (
                    <button
                        type="button"
                        disabled={busy}
                        onClick={() => onChangePlan(enrollment.paymentPlan === "Full" ? "Installments" : "Full")}
                        className="ml-2 font-semibold text-purple-700 underline disabled:opacity-50"
                    >
                        Promeni na „{paymentPlanLabel(enrollment.paymentPlan === "Full" ? "Installments" : "Full").toLowerCase()}”
                    </button>
                )}
            </p>

            <p className="mt-2 text-xs text-zinc-500">
                Prijava: {formatDate(enrollment.createdAt)}
                {enrollment.activatedAt && ` · Početak: ${formatDate(enrollment.activatedAt)}`}
                {enrollment.completedAt && ` · Završen: ${formatDate(enrollment.completedAt)}`}
                {enrollment.cancelledAt && ` · Otkazan: ${formatDate(enrollment.cancelledAt)}`}
            </p>

            <div className="mt-auto flex flex-wrap gap-2 pt-5">
                {(enrollment.status === "Active" || enrollment.status === "Frozen" || enrollment.status === "Completed") && (
                    <Link
                        href={`/courses/${enrollment.courseId}`}
                        className="rounded-full bg-lavender px-5 py-2.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong"
                    >
                        Idi na lekcije
                    </Link>
                )}
                {onCancel && (
                    <button
                        type="button"
                        disabled={busy}
                        onClick={onCancel}
                        className="rounded-full border border-zinc-200 px-5 py-2.5 text-sm font-semibold text-zinc-600 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700 disabled:opacity-50"
                    >
                        Otkaži prijavu
                    </button>
                )}
            </div>
        </li>
    );
}

export default function MyCourses({ plans, onChange }: { plans: Plan[]; onChange: () => void }) {
    function planFor(enrollment: MyEnrollment) {
        return plans.find((plan) => plan.enrollmentId === enrollment.id && plan.status !== "Cancelled");
    }

    const enrollments = useAsync(getMyEnrollments);
    const [busyId, setBusyId] = useState<string | null>(null);
    const [message, setMessage] = useState<{ type: "success" | "error"; text: string } | null>(null);

    const all = [...(enrollments.data ?? [])].sort((a, b) => b.createdAt.localeCompare(a.createdAt));
    const current = all.filter((e) => e.status !== "Completed" && e.status !== "Cancelled");
    const completed = all.filter((e) => e.status === "Completed");
    const cancelled = all.filter((e) => e.status === "Cancelled");

    async function handleCancel(enrollment: MyEnrollment) {
        const name = enrollment.courseName ?? "ovaj kurs";
        if (!window.confirm(`Otkazati prijavu za ${name}? Ovo ne može da se poništi.`)) return;

        setBusyId(enrollment.id);
        setMessage(null);

        try {
            await cancelEnrollment(enrollment.id);
            setMessage({ type: "success", text: `Prijava za ${name} je otkazana.` });
            enrollments.reload();
            onChange();
        } catch (error) {
            setMessage({ type: "error", text: groupsErrorText(error) });
        } finally {
            setBusyId(null);
        }
    }

    async function handleChangePlan(enrollment: MyEnrollment, plan: PaymentPlan) {
        setBusyId(enrollment.id);
        setMessage(null);

        try {
            await changePaymentPlan(enrollment.id, plan);
            setMessage({ type: "success", text: `Način plaćanja je sada: ${paymentPlanLabel(plan).toLowerCase()}.` });
            enrollments.reload();
        } catch (error) {
            setMessage({ type: "error", text: groupsErrorText(error) });
        } finally {
            setBusyId(null);
        }
    }

    if (enrollments.loading && !enrollments.data) {
        return <div className="mt-6"><LoadingState text="Učitavanje tvojih kurseva..." /></div>;
    }

    if (enrollments.error !== undefined && !enrollments.data) {
        return (
            <div className="mt-6">
                <ErrorState error={enrollments.error} serviceName="Servis za upise" onRetry={enrollments.reload} />
            </div>
        );
    }

    if (all.length === 0) {
        return (
            <div className="mt-6 rounded-3xl border border-dashed border-zinc-300 bg-white px-6 py-12 text-center">
                <div className="mx-auto flex h-14 w-14 items-center justify-center rounded-2xl bg-sun text-2xl" aria-hidden="true">📚</div>
                <h3 className="mt-4 text-lg font-semibold text-zinc-900">Još nisi prijavljen/a ni na jedan kurs</h3>
                <p className="mx-auto mt-2 max-w-xl text-sm leading-6 text-zinc-600">
                    Izaberi kurs i način učenja (individualno, u paru ili u grupi), a tvoje prijave će se pojaviti ovde.
                </p>
                <Link href="/enrollment" className="mt-5 inline-flex rounded-full bg-lavender px-5 py-3 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong">
                    Prijavi se na kurs
                </Link>
            </div>
        );
    }

    return (
        <div className="mt-6 flex flex-col gap-8">
            {message && (
                <p
                    role="status"
                    className={`rounded-2xl px-4 py-3 text-sm ${
                        message.type === "success"
                            ? "border border-emerald-200 bg-emerald-50 text-emerald-800"
                            : "border border-red-200 bg-red-50 text-red-700"
                    }`}
                >
                    {message.text}
                </p>
            )}

            {current.length > 0 && (
                <ul className="grid gap-4 md:grid-cols-2">
                    {current.map((enrollment) => (
                        <EnrollmentCard
                            key={enrollment.id}
                            enrollment={enrollment}
                            plan={planFor(enrollment)}
                            busy={busyId !== null}
                            onCancel={SELF_CANCELLABLE.has(enrollment.status) ? () => void handleCancel(enrollment) : undefined}
                            onChangePlan={SELF_CANCELLABLE.has(enrollment.status) ? (plan) => void handleChangePlan(enrollment, plan) : undefined}
                        />
                    ))}
                </ul>
            )}

            {completed.length > 0 && (
                <div>
                    <h3 className="mb-3 text-lg font-semibold text-zinc-900">Završeni</h3>
                    <ul className="grid gap-4 md:grid-cols-2">
                        {completed.map((enrollment) => (
                            <EnrollmentCard key={enrollment.id} enrollment={enrollment} plan={planFor(enrollment)} busy={false} />
                        ))}
                    </ul>
                </div>
            )}

            {cancelled.length > 0 && (
                <details className="rounded-2xl border border-zinc-200 bg-white p-4">
                    <summary className="cursor-pointer text-sm font-semibold text-zinc-600">
                        Otkazane prijave ({cancelled.length})
                    </summary>
                    <ul className="mt-4 grid gap-4 md:grid-cols-2">
                        {cancelled.map((enrollment) => (
                            <EnrollmentCard key={enrollment.id} enrollment={enrollment} busy={false} />
                        ))}
                    </ul>
                </details>
            )}

            <Link href="/enrollment" className="w-fit text-sm font-semibold text-purple-700 hover:underline">
                + Prijavi se na još jedan kurs
            </Link>
        </div>
    );
}
