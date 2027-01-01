"use client";

// Prijava za individualne casove (izbor profesora) i za ucenje u paru (poziv na mejl partnera).

import Link from "next/link";
import { useState } from "react";
import { ErrorState } from "../../components/PanelState";
import { useAsync } from "../../hooks/useAsync";
import { useAuth } from "../../hooks/useAuth";
import { getProfessors } from "../../lib/api/auth";
import { ApiError } from "../../lib/api/http";
import { enrollIndividual, getMyEnrollments, invitePartner, type PaymentPlan } from "../../lib/api/groups";
import { EMAIL_MAX_LENGTH, isValidEmail } from "../../lib/auth/email";
import { groupsErrorText } from "./labels";
import PaymentPlanPicker from "./PaymentPlanPicker";

const fieldClass =
    "mt-2 w-full max-w-md rounded-xl border border-zinc-300 bg-white px-4 py-3 text-sm text-zinc-900 outline-none transition placeholder:text-zinc-400 focus:border-purple-400 focus:ring-2 focus:ring-purple-100";

async function loadOptions(type: "individual" | "pair", courseId: string) {
    const [mine, professors] = await Promise.all([
        getMyEnrollments(),
        type === "individual" ? getProfessors() : Promise.resolve([]),
    ]);

    return { professors, enrolled: mine.some((e) => e.courseId === courseId && e.status !== "Cancelled") };
}

export default function DirectEnrollment({ type, courseId }: { type: "individual" | "pair"; courseId: string }) {
    const { user, isAuthenticated, loading: authLoading } = useAuth();
    const options = useAsync(
        () => (isAuthenticated ? loadOptions(type, courseId) : Promise.resolve(null)),
        `${isAuthenticated}`
    );

    const [professorId, setProfessorId] = useState("");
    const [partnerEmail, setPartnerEmail] = useState("");
    const [plan, setPlan] = useState<PaymentPlan>("Full");
    const [error, setError] = useState("");
    const [fieldError, setFieldError] = useState("");
    const [busy, setBusy] = useState(false);
    const [done, setDone] = useState(false);

    if (authLoading) return null;

    if (!isAuthenticated) {
        return (
            <div className="mt-4 rounded-xl border border-dashed border-purple-200 bg-white px-4 py-4 text-sm text-zinc-600">
                <Link href={`/login?next=${encodeURIComponent(`/enrollment?courseId=${courseId}`)}`} className="font-semibold text-purple-700 hover:underline">
                    Prijavi se
                </Link>{" "}
                na svoj nalog da pošalješ prijavu.
            </div>
        );
    }

    if (done) {
        return (
            <div role="status" className="mt-4 rounded-2xl border border-emerald-200 bg-emerald-50 px-5 py-4 text-sm leading-6 text-emerald-800">
                <p className="font-semibold">{type === "pair" ? "Poziv je poslat!" : "Prijava je poslata!"}</p>
                <p className="mt-1">
                    {type === "pair"
                        ? `Na ${partnerEmail.trim()} stiže mejl sa linkom za potvrdu, koji važi 5 dana. Kad partner prihvati, dogovaramo termine.`
                        : "Profesor će ti se javiti da dogovorite termin. Status prijave pratiš na strani „Moj nalog”."}
                </p>
                <Link href="/my-account" className="mt-3 inline-block font-semibold text-emerald-900 underline">
                    Moj nalog
                </Link>
            </div>
        );
    }

    if (options.error !== undefined && !options.data) {
        return (
            <div className="mt-4">
                <ErrorState error={options.error} serviceName="Servis za upise" onRetry={options.reload} />
            </div>
        );
    }

    if (!options.data) return <p className="mt-4 text-sm text-zinc-500">Učitavanje…</p>;

    if (options.data.enrolled) {
        return (
            <div className="mt-4 rounded-xl border border-purple-200 bg-white px-4 py-4 text-sm text-zinc-700">
                Već si prijavljen/a na ovaj kurs.{" "}
                <Link href="/my-account" className="font-semibold text-purple-700 hover:underline">Pogledaj status na strani „Moj nalog”</Link>
            </div>
        );
    }

    const professors = options.data.professors;

    if (type === "individual" && professors.length === 0) {
        return (
            <p className="mt-4 rounded-xl border border-dashed border-purple-200 bg-white px-4 py-4 text-sm leading-6 text-zinc-600">
                Trenutno nema slobodnih profesora za individualne časove. Piši nam preko kontakt forme na dnu stranice.
            </p>
        );
    }

    function validate() {
        if (type === "individual") return professorId ? "" : "Izaberi profesora.";

        const email = partnerEmail.trim();
        if (!isValidEmail(email)) return "Unesi ispravnu e-mail adresu osobe sa kojom želiš da učiš.";
        if (email.toLowerCase() === user?.email?.toLowerCase()) return "Unesi adresu partnera, a ne svoju.";
        return "";
    }

    async function handleSubmit(event: React.FormEvent) {
        event.preventDefault();

        const problem = validate();
        setFieldError(problem);
        setError("");

        if (problem) {
            document.getElementById(type === "individual" ? "professor" : "partner-email")?.focus();
            return;
        }

        setBusy(true);

        try {
            if (type === "individual") await enrollIndividual(courseId, professorId, plan);
            else await invitePartner(courseId, partnerEmail.trim(), plan);
            setDone(true);
        } catch (err) {
            setError(
                type === "individual" && err instanceof ApiError && err.code === "INVALID_ENROLLMENT"
                    ? "Prijava nije uspela: izabrani profesor više nije dostupan ili već imaš upis na ovaj kurs."
                    : groupsErrorText(err)
            );
            if (type === "individual") options.reload();
        } finally {
            setBusy(false);
        }
    }

    return (
        <form onSubmit={handleSubmit} noValidate className="mt-5 flex flex-col gap-5">
            {type === "individual" ? (
                <div>
                    <label htmlFor="professor" className="block text-sm font-medium text-zinc-700">Profesor</label>
                    <select
                        id="professor"
                        value={professorId}
                        onChange={(event) => { setProfessorId(event.target.value); setFieldError(""); }}
                        aria-invalid={Boolean(fieldError)}
                        aria-describedby="enrollment-field-error"
                        className={fieldClass}
                    >
                        <option value="">Izaberi profesora</option>
                        {professors.map((professor) => (
                            <option key={professor.id} value={professor.id}>{professor.fullName}</option>
                        ))}
                    </select>
                </div>
            ) : (
                <div>
                    <label htmlFor="partner-email" className="block text-sm font-medium text-zinc-700">E-mail partnera</label>
                    <input
                        id="partner-email"
                        type="email"
                        autoComplete="off"
                        maxLength={EMAIL_MAX_LENGTH}
                        value={partnerEmail}
                        onChange={(event) => { setPartnerEmail(event.target.value); setFieldError(""); }}
                        placeholder="ime@email.com"
                        aria-invalid={Boolean(fieldError)}
                        aria-describedby="enrollment-field-error"
                        className={fieldClass}
                    />
                    <p className="mt-2 text-xs text-zinc-500">Partner ne mora da ima nalog, može da ga napravi kad dobije poziv.</p>
                </div>
            )}

            {fieldError && (
                <p id="enrollment-field-error" role="alert" className="-mt-3 text-sm text-red-600">{fieldError}</p>
            )}

            <PaymentPlanPicker value={plan} onChange={setPlan} />

            {error && (
                <p role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</p>
            )}

            <button
                type="submit"
                disabled={busy}
                className="w-fit rounded-full bg-lavender px-7 py-3.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50"
            >
                {busy ? "Šaljem..." : type === "pair" ? "Pošalji poziv" : "Pošalji prijavu"}
            </button>
        </form>
    );
}
