"use client";

import Link from "next/link";
import { useAsync } from "../../hooks/useAsync";
import { getMyInvitations } from "../../lib/api/groups";
import { formatDate } from "./labels";

/** Otvoreni pozivi za ucenje u paru. Bez poziva (ili ako servis ne radi) ne prikazuje nista. */
export default function MyInvitations() {
    const invitations = useAsync(getMyInvitations).data ?? [];

    if (invitations.length === 0) return null;

    return (
        <section aria-labelledby="my-invitations-heading" className="mb-10">
            <h2 id="my-invitations-heading" className="text-2xl font-bold text-zinc-900 sm:text-3xl">Pozivi za mene</h2>
            <ul className="mt-6 grid gap-4 md:grid-cols-2">
                {invitations.map((invitation) => (
                    <li key={invitation.token} className="rounded-3xl border border-purple-200 bg-white p-5 sm:p-6">
                        <p className="break-words font-semibold text-zinc-900">
                            {invitation.inviterName ?? "Tvoj partner"} te poziva na {invitation.courseName ?? "kurs španskog"}
                        </p>
                        <p className="mt-1 text-sm text-zinc-500">Učenje u paru · poziv važi do {formatDate(invitation.expiresAt)}</p>
                        <Link
                            href={`/invitations/${encodeURIComponent(invitation.token)}`}
                            className="mt-4 inline-flex rounded-full bg-lavender px-5 py-2.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong"
                        >
                            Pogledaj poziv
                        </Link>
                    </li>
                ))}
            </ul>
        </section>
    );
}
