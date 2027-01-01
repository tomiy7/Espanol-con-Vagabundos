"use client";

// Premestanje polaznika u drugu otvorenu grupu istog kursa. Upis i uplate ostaju isti.

import { useState } from "react";
import { useAsync } from "../../hooks/useAsync";
import { getGroups, type GroupDetail, type GroupSummary } from "../../lib/api/groups";
import { dayLabel, formatDate, groupsErrorText, timeLabel } from "./labels";

async function loadTargets(group: GroupDetail) {
    const groups = await getGroups({ courseId: group.courseId, type: "Group" });

    return groups.filter(
        (g) => g.id !== group.id && (g.status === "Forming" || g.status === "Ready") && g.memberCount < g.maxSize
    );
}

function describe(group: GroupSummary) {
    const slots = group.slots.map((s) => `${dayLabel(s.dayOfWeek).slice(0, 3).toLowerCase()} ${timeLabel(s.time)}`).join(", ");
    const deadline = group.status === "Forming" && group.formationWindowEndsAt ? `, prijave do ${formatDate(group.formationWindowEndsAt)}` : "";

    return `${slots} (${group.memberCount}/${group.maxSize}${deadline})`;
}

export default function MoveMember({
    group,
    name,
    busy,
    onMove,
    onCancel,
}: {
    group: GroupDetail;
    name: string;
    busy: boolean;
    onMove: (targetId: string) => void;
    onCancel: () => void;
}) {
    const targets = useAsync(() => loadTargets(group), group.id);
    const [targetId, setTargetId] = useState("");

    return (
        <div className="basis-full rounded-2xl bg-mist p-3 text-sm text-zinc-700">
            {targets.loading ? (
                <p>Učitavanje grupa...</p>
            ) : targets.error !== undefined ? (
                <p role="alert" className="text-red-700">{groupsErrorText(targets.error)}</p>
            ) : targets.data?.length === 0 ? (
                <p>Nema druge otvorene grupe sa slobodnim mestom za ovaj kurs.</p>
            ) : (
                <>
                    <select
                        aria-label={`Nova grupa za: ${name}`}
                        value={targetId}
                        onChange={(event) => setTargetId(event.target.value)}
                        className="w-full rounded-xl border border-zinc-200 bg-white px-3 py-2.5 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100"
                    >
                        <option value="">Izaberi grupu...</option>
                        {targets.data?.map((g) => <option key={g.id} value={g.id}>{describe(g)}</option>)}
                    </select>
                    <p className="mt-2 text-xs text-zinc-500">Način plaćanja i uplate ostaju isti. Polaznik dobija mejl sa novim terminima.</p>
                </>
            )}
            <div className="mt-3 flex gap-2">
                {Boolean(targets.data?.length) && (
                    <button
                        type="button"
                        disabled={!targetId || busy}
                        onClick={() => onMove(targetId)}
                        className="rounded-full bg-lavender px-4 py-2 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50"
                    >
                        Premesti u grupu
                    </button>
                )}
                <button
                    type="button"
                    onClick={onCancel}
                    className="rounded-full border border-zinc-200 bg-white px-4 py-2 text-sm font-medium text-zinc-700 transition hover:bg-zinc-50"
                >
                    Odustani
                </button>
            </div>
        </div>
    );
}
