"use client";

// Lista grupa za osoblje. Admin vidi sve, a profesor svoje (i individualne prijave
// upucene njemu), uz mogucnost da pogleda sve.

import Link from "next/link";
import { useState } from "react";
import { Notice } from "../../components/Notice";
import { EmptyState, ErrorState, errorText, LoadingState } from "../../components/PanelState";
import { useAsync } from "../../hooks/useAsync";
import { useAuth } from "../../hooks/useAuth";
import { getGroups, type GroupSummary } from "../../lib/api/groups";
import { useStaffData } from "../staff/useStaffData";
import CreateGroupForm from "./CreateGroupForm";
import FrozenEnrollments from "./FrozenEnrollments";
import { dayLabel, formatDate, groupStatusLabel, groupStatusStyle, groupTypeLabel, timeLabel } from "./labels";

// Zavrsene i rasformirane grupe idu na kraj liste.
const STATUS_ORDER = ["Ready", "Forming", "Active", "Completed", "Dissolved"];

function byStatus(a: GroupSummary, b: GroupSummary) {
    return STATUS_ORDER.indexOf(a.status) - STATUS_ORDER.indexOf(b.status);
}

/** Par i individualno: osoblje jos nije dodelilo termine. */
function needsSlots(group: GroupSummary) {
    return (group.status === "Forming" || group.status === "Ready") && group.slots.some((slot) => !slot.professorId);
}

export default function StaffGroups({ basePath, mineOnly = false }: { basePath: string; mineOnly?: boolean }) {
    const { user } = useAuth();
    const userId = user?.id ?? "";
    const [showAll, setShowAll] = useState(!mineOnly);
    const groups = useAsync(() => getGroups(showAll ? {} : { professorId: userId }), `${showAll}:${userId}`);
    const staff = useStaffData();
    const [showForm, setShowForm] = useState(false);
    const [created, setCreated] = useState(false);

    // Profesor otvara grupu samo sa sobom, admin sa bilo kim.
    const professors = (staff.data?.professors ?? []).filter((p) => !mineOnly || p.id === userId);
    const list = [...(groups.data ?? [])].sort(byStatus);

    return (
        <section aria-labelledby="groups-heading">
            <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
                <div>
                    <h2 id="groups-heading" className="text-2xl font-bold text-zinc-900">
                        {showAll ? "Grupe" : "Moje grupe"}
                    </h2>
                    <p className="mt-1 text-sm text-zinc-600">
                        {showAll
                            ? "Otvori novu grupu, dodaj polaznike i pokreni grupu kad je popunjena."
                            : "Grupe u kojima držiš bar jedan termin i individualne prijave upućene tebi."}
                    </p>
                </div>

                <div className="flex flex-wrap gap-2">
                    {mineOnly && (
                        <button
                            type="button"
                            onClick={() => setShowAll(!showAll)}
                            className="rounded-full border border-zinc-200 bg-white px-5 py-2.5 text-sm font-semibold text-zinc-700 transition hover:bg-zinc-50"
                        >
                            {showAll ? "Samo moje" : "Prikaži sve"}
                        </button>
                    )}
                    {!showForm && (
                        <button
                            type="button"
                            disabled={!staff.data}
                            onClick={() => {
                                setShowForm(true);
                                setCreated(false);
                            }}
                            className="rounded-full bg-zinc-900 px-5 py-2.5 text-sm font-semibold text-white transition hover:bg-zinc-700 disabled:opacity-50"
                        >
                            + Nova grupa
                        </button>
                    )}
                </div>
            </div>

            {staff.error !== undefined && !staff.loading && (
                <p className="mb-5 rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800">
                    Profesori i kursevi nisu učitani ({errorText(staff.error, "Servis")}). Nova grupa ne može da se napravi dok se ne učitaju.
                </p>
            )}

            <Notice message={created ? { type: "success", text: "Grupa je napravljena." } : null} className="mb-5" />

            {showForm && staff.data && (
                <CreateGroupForm
                    courses={staff.data.courses}
                    professors={professors}
                    onCancel={() => setShowForm(false)}
                    onCreated={() => {
                        setShowForm(false);
                        setCreated(true);
                        groups.reload();
                    }}
                />
            )}

            {groups.loading ? (
                <LoadingState text="Učitavanje grupa..." />
            ) : groups.error !== undefined ? (
                <ErrorState error={groups.error} serviceName="Servis za grupe" onRetry={groups.reload} />
            ) : list.length === 0 ? (
                <EmptyState>
                    {showAll
                        ? "Još nema grupa. Napravi prvu preko dugmeta „Nova grupa”."
                        : "Još nemaš dodeljenih grupa. Napravi novu ili pogledaj sve grupe."}
                </EmptyState>
            ) : (
                <ul className="grid gap-4 md:grid-cols-2">
                    {list.map((group) => (
                        <li key={group.id}>
                            <Link
                                href={`${basePath}/${group.id}`}
                                className="group flex h-full flex-col rounded-2xl border border-zinc-200 bg-white p-5 transition hover:border-purple-300 hover:shadow-sm"
                            >
                                <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-2">
                                    <div className="min-w-0">
                                        <p className="text-sm font-medium text-purple-700">{groupTypeLabel(group.type)}</p>
                                        <p className="mt-1 font-semibold text-zinc-900 group-hover:text-purple-700">
                                            {staff.data?.courseName(group.courseId) ?? (staff.loading ? "..." : "Kurs")}
                                        </p>
                                    </div>
                                    <span className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-semibold ${groupStatusStyle(group.status)}`}>
                                        {groupStatusLabel(group.status)}
                                    </span>
                                </div>

                                {needsSlots(group) ? (
                                    <p className="my-4 text-sm font-medium text-amber-800">
                                        Čeka dodelu termina
                                        {group.requestedProfessorId && (
                                            <span className="font-normal text-zinc-500">
                                                {" · "}
                                                {group.requestedProfessorId === userId
                                                    ? "izabrao/la je tebe"
                                                    : `izabran profesor: ${staff.data?.professorName(group.requestedProfessorId) ?? "..."}`}
                                            </span>
                                        )}
                                    </p>
                                ) : (
                                    <ul className="my-4 space-y-1 text-sm text-zinc-700">
                                        {group.slots.map((slot) => (
                                            <li key={slot.slotIndex}>
                                                {dayLabel(slot.dayOfWeek)} {timeLabel(slot.time)}
                                                {slot.professorId === userId ? (
                                                    <span className="ml-2 text-xs text-purple-600">tvoj termin</span>
                                                ) : (
                                                    <span className="text-zinc-500"> · {staff.data?.professorName(slot.professorId) ?? "..."}</span>
                                                )}
                                            </li>
                                        ))}
                                    </ul>
                                )}

                                <div className="mt-auto flex flex-wrap items-center justify-between gap-2 border-t border-zinc-100 pt-4 text-sm">
                                    <span className="font-medium text-zinc-800">
                                        {group.memberCount} / {group.maxSize} polaznika
                                        <span className="font-normal text-zinc-500"> (min {group.minSize})</span>
                                    </span>
                                    {group.status === "Forming" && group.formationWindowEndsAt && (
                                        <span className="text-xs text-zinc-500">Prijave do {formatDate(group.formationWindowEndsAt)}</span>
                                    )}
                                </div>
                            </Link>
                        </li>
                    ))}
                </ul>
            )}

            <FrozenEnrollments basePath={basePath} />
        </section>
    );
}
