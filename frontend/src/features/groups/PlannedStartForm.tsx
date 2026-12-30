"use client";

// Datum prvog casa grupe (PUT /groups/{id}/planned-start), za profesora i admina.
// Kad grupa ima dovoljno clanova i datum, postaje potvrdjena i ucenici dobijaju mejl.
// Menja se samo pre starta grupe; pomeranje potvrdjene grupe salje ucenicima novi mejl.

import { useState } from "react";
import { schedulePlannedStart, type GroupDetail } from "../../lib/api/groups";
import { formatDateTime, groupsErrorText } from "./labels";

/** ISO -> vrednost za <input type="datetime-local"> u lokalnoj zoni. */
function toLocalInput(iso: string | null) {
    if (!iso) return "";

    const date = new Date(iso);
    const pad = (n: number) => String(n).padStart(2, "0");

    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function PlannedStartForm({
    group,
    onSaved,
}: {
    group: Pick<GroupDetail, "id" | "status" | "plannedStartAt" | "confirmedAt">;
    onSaved: () => void;
}) {
    const [value, setValue] = useState(toLocalInput(group.plannedStartAt));
    const [busy, setBusy] = useState(false);
    const [message, setMessage] = useState<{ type: "success" | "error"; text: string } | null>(null);

    const editable = group.status === "Forming" || group.status === "Ready";

    async function handleSave(event: React.FormEvent) {
        event.preventDefault();
        setMessage(null);

        if (!value) {
            setMessage({ type: "error", text: "Izaberi datum i vreme prvog časa." });
            return;
        }

        const date = new Date(value);

        if (date.getTime() <= Date.now()) {
            setMessage({ type: "error", text: "Datum prvog časa mora biti u budućnosti." });
            return;
        }

        const moving = group.confirmedAt !== null && group.plannedStartAt !== null;
        if (moving && !window.confirm("Grupa je već potvrđena. Polaznici će dobiti mejl o novom datumu. Nastaviti?")) {
            return;
        }

        setBusy(true);

        try {
            await schedulePlannedStart(group.id, date.toISOString());
            setMessage({ type: "success", text: "Datum prvog časa je sačuvan." });
            onSaved();
        } catch (error) {
            setMessage({ type: "error", text: groupsErrorText(error) });
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className="mt-6 rounded-2xl border border-purple-100 bg-mist p-4 sm:p-5">
            <h3 className="text-sm font-semibold text-zinc-900">Prvi čas</h3>

            <p className="mt-1 text-sm text-zinc-600">
                {group.plannedStartAt ? formatDateTime(group.plannedStartAt) : "Datum još nije postavljen."}
                {group.confirmedAt && (
                    <span className="ml-2 rounded-full bg-emerald-50 px-2 py-0.5 text-xs font-semibold text-emerald-700">
                        Grupa potvrđena
                    </span>
                )}
            </p>

            {editable && (
                <form onSubmit={handleSave} className="mt-3 flex flex-wrap items-end gap-3">
                    <label className="flex min-w-0 max-w-full flex-col gap-1 text-xs font-medium text-zinc-600">
                        {group.plannedStartAt ? "Pomeri na" : "Postavi datum"}
                        <input
                            type="datetime-local"
                            value={value}
                            onChange={(event) => setValue(event.target.value)}
                            className="min-w-0 max-w-full rounded-xl border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100"
                        />
                    </label>

                    <button
                        type="submit"
                        disabled={busy}
                        className="rounded-full bg-purple-600 px-5 py-2.5 text-sm font-semibold text-white transition hover:bg-purple-700 disabled:opacity-50"
                    >
                        {busy ? "Čuvam..." : "Sačuvaj datum"}
                    </button>
                </form>
            )}

            {editable && !group.confirmedAt && (
                <p className="mt-2 text-xs text-zinc-500">
                    Kad grupa ima dovoljno polaznika i datum, potvrđuje se i polaznici dobijaju mejl sa detaljima.
                </p>
            )}

            {message && (
                <p
                    role={message.type === "error" ? "alert" : "status"}
                    className={`mt-3 text-sm ${message.type === "error" ? "text-red-600" : "text-emerald-700"}`}
                >
                    {message.text}
                </p>
            )}
        </div>
    );
}
