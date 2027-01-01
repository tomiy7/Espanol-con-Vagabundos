"use client";

// Link iz mejla: poziv za ucenje u paru. Pregled je javan, a odgovor trazi prijavu
// nalogom sa mejlom na koji je poziv stigao.

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { AuthAlert, AuthCard, authButtonClass, authLinkClass } from "../../../src/components/AuthCard";
import PaymentPlanPicker from "../../../src/features/groups/PaymentPlanPicker";
import { groupsErrorText } from "../../../src/features/groups/labels";
import { useAsync } from "../../../src/hooks/useAsync";
import { useAuth } from "../../../src/hooks/useAuth";
import { ApiError } from "../../../src/lib/api/http";
import { acceptInvitation, declineInvitation, getInvitation, type PaymentPlan } from "../../../src/lib/api/groups";

const CLOSED_TEXT = {
    Accepted: "Ovaj poziv je već prihvaćen.",
    Declined: "Ovaj poziv je odbijen.",
    Expired: "Ovaj poziv je istekao. Zamoli partnera da pošalje novi.",
};

export default function InvitationPage() {
    const { token } = useParams<{ token: string }>();
    const { user, isAuthenticated, loading: authLoading } = useAuth();
    const invitation = useAsync(() => getInvitation(token), token);

    const [plan, setPlan] = useState<PaymentPlan>("Full");
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const [answer, setAnswer] = useState<"accepted" | "declined" | null>(null);

    if (invitation.loading || authLoading) return <AuthCard title="Učitavanje poziva..." />;

    if (answer) {
        return (
            <AuthCard
                title={answer === "accepted" ? "Poziv je prihvaćen" : "Poziv je odbijen"}
                description={
                    answer === "accepted"
                        ? "Javićemo ti se da dogovorimo termine. Kurs i uplate pratiš na strani „Moj nalog”."
                        : "Partner će moći da pozove nekog drugog."
                }
            >
                <Link href={answer === "accepted" ? "/my-account" : "/courses"} className={authLinkClass}>
                    {answer === "accepted" ? "Moj nalog" : "Pogledaj kurseve"}
                </Link>
            </AuthCard>
        );
    }

    const data = invitation.data;

    if (!data) {
        const missing = invitation.error instanceof ApiError && invitation.error.status === 404;

        return (
            <AuthCard
                title={missing ? "Poziv ne postoji" : "Poziv nije učitan"}
                description={missing ? "Proveri da li je link iz mejla ceo." : groupsErrorText(invitation.error)}
            >
                {!missing && (
                    <button type="button" onClick={invitation.reload} className={authButtonClass}>Pokušaj ponovo</button>
                )}
            </AuthCard>
        );
    }

    const closed = data.status !== "Pending" ? CLOSED_TEXT[data.status] : data.isExpired ? CLOSED_TEXT.Expired : null;

    if (closed) {
        return (
            <AuthCard title="Poziv više ne važi" description={closed}>
                <Link href="/courses" className={authLinkClass}>Pogledaj kurseve</Link>
            </AuthCard>
        );
    }

    const description = `${data.inviterName ?? "Tvoj partner"} te poziva da zajedno pohađate ${data.courseName ? `kurs „${data.courseName}”` : "kurs španskog"}.`;

    if (!isAuthenticated) {
        return (
            <AuthCard title="Poziv za učenje u paru" description={description}>
                <p className="mb-5 text-sm leading-6 text-zinc-600">
                    Prijavi se ili napravi nalog sa mejlom na koji je poziv stigao. Posle registracije poziv te čeka na strani „Moj nalog”.
                </p>
                <div className="flex flex-col gap-4">
                    <Link href={`/login?next=${encodeURIComponent(`/invitations/${token}`)}`} className={`${authButtonClass} text-center`}>
                        Prijavi se
                    </Link>
                    <Link href="/register" className={`${authLinkClass} text-center`}>Napravi nalog</Link>
                </div>
            </AuthCard>
        );
    }

    async function respond(accept: boolean) {
        if (!accept && !window.confirm("Odbiti poziv? Ovo ne može da se poništi.")) return;

        setBusy(true);
        setError("");

        try {
            if (accept) await acceptInvitation(token, plan);
            else await declineInvitation(token);
            setAnswer(accept ? "accepted" : "declined");
        } catch (err) {
            setError(
                err instanceof ApiError && err.status === 404
                    ? `Poziv nije za nalog ${user?.email ?? "kojim si prijavljen/a"}. Prijavi se nalogom sa mejlom na koji je stigao.`
                    : groupsErrorText(err)
            );
        } finally {
            setBusy(false);
        }
    }

    return (
        <AuthCard title="Poziv za učenje u paru" description={description}>
            {error && <AuthAlert tone="error">{error}</AuthAlert>}

            <PaymentPlanPicker value={plan} onChange={setPlan} />

            <div className="mt-6 flex flex-col gap-3">
                <button type="button" disabled={busy} onClick={() => void respond(true)} className={authButtonClass}>
                    {busy ? "Šaljem..." : "Prihvati poziv"}
                </button>
                <button
                    type="button"
                    disabled={busy}
                    onClick={() => void respond(false)}
                    className="rounded-full border border-zinc-200 px-5 py-3 text-sm font-semibold text-zinc-600 transition hover:bg-zinc-50 disabled:opacity-50"
                >
                    Odbij
                </button>
            </div>
        </AuthCard>
    );
}
