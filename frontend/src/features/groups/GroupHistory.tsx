"use client";

import { useState } from "react";
import { useAsync } from "../../hooks/useAsync";
import { getAudit, type AuditEntry } from "../../lib/api/groups";
import { formatDateTime, groupsErrorText } from "./labels";

const ACTIONS: Record<string, string> = {
    CreateGroup: "Grupa napravljena",
    AddMember: "Dodat polaznik",
    MoveMember: "Polaznik premešten u drugu grupu",
    AssignSlot: "Dodeljen ili izmenjen termin",
    SchedulePlannedStart: "Postavljen datum prvog časa",
    StartGroup: "Grupa pokrenuta",
    CompleteGroup: "Grupa završena",
    DissolveGroup: "Grupa zatvorena",
    ConfirmPayment: "Uplata potvrđena",
    CancelPayment: "Uplata poništena",
    ReissuePayment: "Uplatnica ponovo izdata",
    ChangePlanKind: "Promenjen način plaćanja",
    ResolveReview: "Upisana odluka",
};

type HistoryProps = {
    entityId: string;
    actorName: (id: string) => string;
    load?: (entityId: string) => Promise<AuditEntry[]>;
    className?: string;
};

function Entries({ entityId, actorName, load = getAudit }: HistoryProps) {
    const audit = useAsync(() => load(entityId), entityId);

    if (audit.loading) return <p className="mt-3 text-sm text-zinc-500">Učitavanje istorije...</p>;
    if (audit.error !== undefined) return <p role="alert" className="mt-3 text-sm text-red-700">{groupsErrorText(audit.error)}</p>;
    if (audit.data?.length === 0) return <p className="mt-3 text-sm text-zinc-500">Još nema izmena.</p>;

    return (
        <ul className="mt-3 divide-y divide-zinc-100 text-sm">
            {audit.data?.map((entry) => (
                <li key={entry.id} className="flex flex-wrap justify-between gap-x-4 gap-y-1 py-2.5">
                    <span className="text-zinc-800">{ACTIONS[entry.action] ?? entry.action}</span>
                    <span className="text-zinc-500">{actorName(entry.actorUserId)} · {formatDateTime(entry.createdAt)}</span>
                </li>
            ))}
        </ul>
    );
}

/** Ko je sta menjao na grupi ili planu placanja; ucitava se tek kad se otvori. */
export default function GroupHistory(props: HistoryProps) {
    const [open, setOpen] = useState(false);

    return (
        <details onToggle={(event) => setOpen(event.currentTarget.open)} className={props.className ?? "rounded-3xl border border-zinc-200 bg-white p-6 sm:px-8"}>
            <summary className="cursor-pointer text-sm font-semibold text-zinc-700">Istorija izmena</summary>
            {open && <Entries {...props} />}
        </details>
    );
}
