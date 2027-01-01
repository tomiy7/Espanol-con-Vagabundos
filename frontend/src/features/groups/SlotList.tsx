"use client";

// Termini grupe. Za par i individualno osoblje dodeljuje dan, vreme i profesora posle upisa.

import { useState } from "react";
import type { Professor } from "../../lib/api/auth";
import { assignSlot, type DayOfWeek, type GroupDetail, type Slot } from "../../lib/api/groups";
import { DAYS, dayLabel, groupsErrorText, timeLabel } from "./labels";

const inputClass =
    "min-w-0 rounded-xl border border-zinc-200 bg-white px-3 py-2 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100";

function SlotForm({
    groupId,
    slot,
    professors,
    defaultProfessorId,
    onSaved,
    onCancel,
}: {
    groupId: string;
    slot: Slot;
    professors: Professor[];
    defaultProfessorId: string;
    onSaved: () => void;
    onCancel: () => void;
}) {
    const [day, setDay] = useState<DayOfWeek>(slot.dayOfWeek ?? "Monday");
    const [time, setTime] = useState(slot.time ? timeLabel(slot.time) : "18:00");
    const [professorId, setProfessorId] = useState(slot.professorId ?? defaultProfessorId);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const number = slot.slotIndex + 1;

    async function handleSubmit(event: React.FormEvent) {
        event.preventDefault();

        if (!time || !professorId) {
            setError("Izaberi vreme i profesora.");
            return;
        }

        setBusy(true);
        setError("");

        try {
            await assignSlot(groupId, { slotIndex: slot.slotIndex, dayOfWeek: day, time: `${time}:00`, professorId });
            onSaved();
        } catch (err) {
            setError(groupsErrorText(err));
            setBusy(false);
        }
    }

    return (
        <form onSubmit={handleSubmit} className="my-2 rounded-2xl bg-mist p-3">
            <div className="grid gap-2 sm:grid-cols-[150px_120px_1fr]">
                <select aria-label={`Dan, termin ${number}`} value={day} onChange={(e) => setDay(e.target.value as DayOfWeek)} className={inputClass}>
                    {DAYS.map((d) => <option key={d.value} value={d.value}>{d.label}</option>)}
                </select>
                <input aria-label={`Vreme, termin ${number}`} type="time" value={time} onChange={(e) => setTime(e.target.value)} className={inputClass} />
                <select aria-label={`Profesor, termin ${number}`} value={professorId} onChange={(e) => setProfessorId(e.target.value)} className={inputClass}>
                    <option value="">Izaberi profesora</option>
                    {professors.map((p) => <option key={p.id} value={p.id}>{p.fullName}</option>)}
                </select>
            </div>
            {error && <p role="alert" className="mt-2 text-sm text-red-600">{error}</p>}
            <div className="mt-3 flex gap-2">
                <button type="submit" disabled={busy} className="rounded-full bg-lavender px-4 py-2 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50">
                    {busy ? "Čuvam..." : "Sačuvaj termin"}
                </button>
                <button type="button" onClick={onCancel} className="rounded-full border border-zinc-200 bg-white px-4 py-2 text-sm font-medium text-zinc-700 transition hover:bg-zinc-50">
                    Odustani
                </button>
            </div>
        </form>
    );
}

export default function SlotList({
    group,
    professors,
    professorName,
    userId,
    onSaved,
}: {
    group: GroupDetail;
    professors: Professor[];
    professorName: (id: string | null) => string;
    userId?: string;
    onSaved: () => void;
}) {
    const [editing, setEditing] = useState<number | null>(null);
    const editable = group.status === "Forming" || group.status === "Ready" || group.status === "Active";

    return (
        <ul className="mt-2 space-y-1 text-sm">
            {group.slots.map((slot) => {
                const mine = slot.professorId !== null && slot.professorId === userId;

                if (editing === slot.slotIndex) {
                    return (
                        <li key={slot.slotIndex}>
                            <SlotForm
                                groupId={group.id}
                                slot={slot}
                                professors={professors}
                                defaultProfessorId={group.requestedProfessorId ?? ""}
                                onSaved={() => { setEditing(null); onSaved(); }}
                                onCancel={() => setEditing(null)}
                            />
                        </li>
                    );
                }

                return (
                    <li key={slot.slotIndex} className="text-zinc-700">
                        {slot.professorId ? (
                            <>
                                <span className={mine ? "font-medium text-zinc-900" : undefined}>
                                    {dayLabel(slot.dayOfWeek)} {timeLabel(slot.time)}
                                </span>
                                <span className="text-zinc-500"> · {professorName(slot.professorId)}</span>
                                {mine && <span className="ml-2 text-xs text-purple-600">tvoj termin</span>}
                            </>
                        ) : (
                            <span className="text-zinc-500">{slot.slotIndex + 1}. termin nije dodeljen</span>
                        )}
                        {editable && (
                            <button
                                type="button"
                                disabled={professors.length === 0}
                                onClick={() => setEditing(slot.slotIndex)}
                                aria-label={`${slot.professorId ? "Izmeni" : "Dodeli"} termin ${slot.slotIndex + 1}`}
                                className="ml-2 font-semibold text-purple-700 hover:underline disabled:opacity-50"
                            >
                                {slot.professorId ? "Izmeni" : "Dodeli"}
                            </button>
                        )}
                    </li>
                );
            })}
        </ul>
    );
}
