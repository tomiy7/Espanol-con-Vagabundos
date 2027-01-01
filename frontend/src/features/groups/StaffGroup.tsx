"use client";

// Strana jedne grupe za osoblje. Profesor i admin imaju ista prava, pa dele isti prikaz.

import Link from "next/link";
import { useState } from "react";
import { useAsync } from "../../hooks/useAsync";
import { useAuth } from "../../hooks/useAuth";
import { useStaffData } from "../staff/useStaffData";
import StudentSearch from "../staff/StudentSearch";
import { Notice, type NoticeMessage } from "../../components/Notice";
import { ErrorState, LoadingState } from "../../components/PanelState";
import {
    enrollmentStatusLabel,
    formatDate,
    groupStatusLabel,
    groupStatusStyle,
    groupTypeLabel,
    groupsErrorText,
} from "./labels";
import PlannedStartForm from "./PlannedStartForm";
import GroupHistory from "./GroupHistory";
import MoveMember from "./MoveMember";
import PaymentPlanPicker from "./PaymentPlanPicker";
import SlotList from "./SlotList";
import type { StudentSearchResult } from "../../lib/api/auth";
import {
    addGroupMember,
    cancelEnrollment,
    completeGroup,
    dissolveGroup,
    freezeEnrollment,
    getGroup,
    moveGroupMember,
    startGroup,
    unfreezeEnrollment,
    type GroupMember,
    type PaymentPlan,
} from "../../lib/api/groups";
import { ArrowLeftIcon } from "../../components/icons";

export default function StaffGroup({
    groupId,
    backHref,
    backLabel,
}: {
    groupId: string;
    backHref: string;
    backLabel: string;
}) {
    const { user } = useAuth();
    const group = useAsync(() => getGroup(groupId), groupId);
    const staff = useStaffData();

    const [student, setStudent] = useState<StudentSearchResult | null>(null);
    const [plan, setPlan] = useState<PaymentPlan>("Full");
    const [movingId, setMovingId] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);
    const [notice, setNotice] = useState<NoticeMessage | null>(null);

    const data = group.data;
    const memberIds = new Set(
        (data?.members ?? []).filter((m) => m.status !== "Cancelled").map((m) => m.userId)
    );
    const canAddMembers = data && data.type === "Group" && (data.status === "Forming" || data.status === "Ready") && memberIds.size < data.maxSize;
    const canStart = data && (data.status === "Forming" || data.status === "Ready");

    async function run(action: () => Promise<unknown>, successText: string) {
        setBusy(true);
        setNotice(null);

        try {
            await action();
            setNotice({ type: "success", text: successText });
            group.reload();
        } catch (error) {
            setNotice({ type: "error", text: groupsErrorText(error) });
            // Grupa se mogla promeniti u medjuvremenu (npr. popunila se), pa osvezavamo prikaz.
            group.reload();
        } finally {
            setBusy(false);
        }
    }

    function handleAddMember() {
        if (!student) return;

        void run(() => addGroupMember(groupId, student.id, plan), `Dodato u grupu: ${student.fullName || student.username}.`);
        setStudent(null);
        setPlan("Full");
    }

    function handleMove(member: GroupMember, targetId: string) {
        void run(() => moveGroupMember(groupId, member.enrollmentId, targetId), `Premešteno u drugu grupu: ${memberName(member)}.`);
        setMovingId(null);
    }

    function handleStart() {
        if (!data) return;

        const belowMinimum = data.status === "Forming";
        const question = belowMinimum
            ? `Grupa nema minimalan broj polaznika (${memberIds.size} od min ${data.minSize}). Svejedno je pokrenuti?`
            : "Pokrenuti grupu? Polaznicima se otvara kurs.";

        if (!window.confirm(question)) return;

        void run(() => startGroup(groupId, belowMinimum), "Grupa je pokrenuta.");
    }

    function handleComplete() {
        if (!window.confirm("Završiti grupu? Ovo se teško vraća. Grupa se inače sama završi kad svi polaznici završe kurs.")) return;

        void run(() => completeGroup(groupId), "Grupa je završena.");
    }

    function handleDissolve() {
        if (!window.confirm("Zatvoriti praznu grupu? Termini profesora se oslobađaju. Ovo ne može da se poništi.")) return;

        void run(() => dissolveGroup(groupId), "Grupa je zatvorena.");
    }

    function memberName(member: GroupMember) {
        return member.fullName || "Nepoznat polaznik";
    }

    function handleFreeze(member: GroupMember) {
        if (!window.confirm(`Zamrznuti upis: ${memberName(member)}? Otvorene lekcije mu ostaju, a nove se ne otključavaju dok se upis ne odmrzne.`)) return;

        void run(() => freezeEnrollment(member.enrollmentId), `Upis je zamrznut: ${memberName(member)}.`);
    }

    function handleUnfreeze(member: GroupMember) {
        void run(() => unfreezeEnrollment(member.enrollmentId), `Upis je odmrznut: ${memberName(member)}.`);
    }

    function handleCancel(member: GroupMember) {
        if (!window.confirm(`Otkazati upis: ${memberName(member)}? Ovo ne može da se poništi.`)) return;

        void run(() => cancelEnrollment(member.enrollmentId), `Upis je otkazan: ${memberName(member)}.`);
    }

    return (
        <section>
            <Link href={backHref} className="mb-5 inline-flex items-center gap-2 text-sm font-medium text-zinc-600 hover:text-zinc-900">
                <ArrowLeftIcon /> {backLabel}
            </Link>

            {group.loading && !data ? (
                <LoadingState text="Učitavanje grupe..." />
            ) : group.error !== undefined && !data ? (
                <ErrorState error={group.error} serviceName="Servis za grupe" onRetry={group.reload} />
            ) : data ? (
                <div className="flex flex-col gap-6">
                    <Notice message={notice} />

                    <div className="rounded-3xl border border-zinc-200 bg-white p-6 sm:p-8">
                        <div className="flex flex-wrap items-start justify-between gap-4">
                            <div>
                                <p className="text-sm font-medium text-purple-700">
                                    {groupTypeLabel(data.type)}
                                </p>
                                <h2 className="mt-1 text-2xl font-bold text-zinc-900">
                                    {staff.data?.courseName(data.courseId) ?? (staff.loading ? "..." : "Kurs")}
                                </h2>
                            </div>
                            <span className={`rounded-full px-3 py-1 text-sm font-semibold ${groupStatusStyle(data.status)}`}>
                                {groupStatusLabel(data.status)}
                            </span>
                        </div>

                        <dl className="mt-6 grid gap-3 text-sm sm:grid-cols-3">
                            <div className="rounded-2xl bg-mist p-4">
                                <dt className="text-sm text-zinc-500">Polaznika</dt>
                                <dd className="mt-1 font-medium text-zinc-800">
                                    {memberIds.size} / {data.maxSize} (min {data.minSize})
                                </dd>
                            </div>
                            <div className="rounded-2xl bg-mist p-4">
                                <dt className="text-sm text-zinc-500">Prijave do</dt>
                                <dd className="mt-1 font-medium text-zinc-800">{formatDate(data.formationWindowEndsAt)}</dd>
                            </div>
                            <div className="rounded-2xl bg-mist p-4">
                                <dt className="text-sm text-zinc-500">Počela</dt>
                                <dd className="mt-1 font-medium text-zinc-800">{formatDate(data.startedAt)}</dd>
                            </div>
                        </dl>

                        <h3 className="mt-6 text-sm font-semibold text-zinc-900">Termini</h3>
                        {data.requestedProfessorId && (
                            <p className="mt-1 text-sm text-zinc-600">
                                Polaznik je izabrao profesora: {staff.data?.professorName(data.requestedProfessorId) ?? "..."}
                            </p>
                        )}
                        <SlotList
                            group={data}
                            professors={staff.data?.professors ?? []}
                            professorName={(id) => staff.data?.professorName(id) ?? "..."}
                            userId={user?.id}
                            onSaved={group.reload}
                        />

                        <PlannedStartForm
                            key={data.id}
                            group={data}
                            onSaved={group.reload}
                        />

                        {canStart && (
                            <button
                                type="button"
                                disabled={busy}
                                onClick={handleStart}
                                className="mt-6 rounded-full bg-zinc-900 px-5 py-2.5 text-sm font-semibold text-white transition hover:bg-zinc-700 disabled:opacity-50"
                            >
                                Pokreni grupu
                            </button>
                        )}

                        {data.type === "Group" && ["Forming", "Ready"].includes(data.status) && data.members.every((m) => m.status === "Cancelled") && (
                            <button
                                type="button"
                                disabled={busy}
                                onClick={handleDissolve}
                                className="mt-6 rounded-full border border-zinc-200 px-5 py-2.5 text-sm font-medium text-zinc-700 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700 disabled:opacity-50"
                            >
                                Zatvori praznu grupu
                            </button>
                        )}

                        {data.status === "Active" && (
                            <button
                                type="button"
                                disabled={busy}
                                onClick={handleComplete}
                                className="mt-6 rounded-full border border-zinc-300 px-5 py-2.5 text-sm font-semibold text-zinc-700 transition hover:bg-zinc-100 disabled:opacity-50"
                            >
                                Završi grupu
                            </button>
                        )}
                    </div>

                    <div className="rounded-3xl border border-zinc-200 bg-white p-6 sm:p-8">
                        <h3 className="text-lg font-semibold text-zinc-900">Polaznici</h3>

                        {data.members.length > 0 && data.members.every((m) => !m.email && !m.phone) && (
                            <p className="mt-3 text-sm text-amber-700">Kontakti polaznika trenutno nisu dostupni.</p>
                        )}

                        {data.members.length === 0 ? (
                            <p className="mt-3 text-sm text-zinc-500">U grupi još nema polaznika.</p>
                        ) : (
                            <ul className="mt-4 divide-y divide-zinc-100">
                                {data.members.map((member) => {
                                    const canMove =
                                        canStart && data.type === "Group" && (member.status === "Searching" || member.status === "Ready");

                                    return (
                                        <li key={member.enrollmentId} className="flex flex-wrap items-center justify-between gap-2 py-3">
                                            <div className="min-w-0">
                                                <p className="break-words font-medium text-zinc-900">
                                                    {memberName(member)}
                                                </p>
                                                {(member.phone || member.email) && (
                                                    <p className="wrap-anywhere text-sm text-zinc-500">
                                                        {member.phone ? (
                                                            <a href={`tel:${member.phone}`} className="text-purple-700 hover:underline">{member.phone}</a>
                                                        ) : (
                                                            "bez telefona"
                                                        )}
                                                        {" · "}
                                                        {member.email ? (
                                                            <a href={`mailto:${member.email}`} className="hover:underline">{member.email}</a>
                                                        ) : (
                                                            "bez mejla"
                                                        )}
                                                    </p>
                                                )}
                                            </div>
                                            <div className="flex flex-wrap items-center gap-2">
                                                <span className="rounded-full bg-zinc-100 px-2.5 py-1 text-xs font-semibold text-zinc-600">
                                                    {enrollmentStatusLabel(member.status)}
                                                </span>
                                                {canMove && (
                                                    <button
                                                        type="button"
                                                        disabled={busy}
                                                        onClick={() => setMovingId(movingId === member.enrollmentId ? null : member.enrollmentId)}
                                                        className="rounded-full px-2.5 py-1 text-xs font-medium transition disabled:opacity-50 text-zinc-600 hover:bg-zinc-100"
                                                    >
                                                        Premesti
                                                    </button>
                                                )}
                                                {member.status === "Active" && (
                                                    <button
                                                        type="button"
                                                        disabled={busy}
                                                        onClick={() => handleFreeze(member)}
                                                        className="rounded-full px-2.5 py-1 text-xs font-medium transition disabled:opacity-50 text-zinc-600 hover:bg-zinc-100"
                                                    >
                                                        Zamrzni
                                                    </button>
                                                )}
                                                {member.status === "Frozen" && (
                                                    <button
                                                        type="button"
                                                        disabled={busy}
                                                        onClick={() => handleUnfreeze(member)}
                                                        className="rounded-full px-2.5 py-1 text-xs font-medium transition disabled:opacity-50 text-zinc-600 hover:bg-zinc-100"
                                                    >
                                                        Odmrzni
                                                    </button>
                                                )}
                                                {member.status !== "Cancelled" && member.status !== "Completed" && (
                                                    <button
                                                        type="button"
                                                        disabled={busy}
                                                        onClick={() => handleCancel(member)}
                                                        className="rounded-full px-2.5 py-1 text-xs font-medium transition disabled:opacity-50 text-red-600 hover:bg-red-50"
                                                    >
                                                        Otkaži upis
                                                    </button>
                                                )}
                                            </div>
                                            {canMove && movingId === member.enrollmentId && (
                                                <MoveMember
                                                    group={data}
                                                    name={memberName(member)}
                                                    busy={busy}
                                                    onMove={(targetId) => handleMove(member, targetId)}
                                                    onCancel={() => setMovingId(null)}
                                                />
                                            )}
                                        </li>
                                    );
                                })}
                            </ul>
                        )}

                        {canAddMembers && (
                            <div className="mt-6 border-t border-zinc-100 pt-5">
                                <h4 className="mb-3 text-sm font-semibold text-zinc-900">Dodaj polaznika</h4>
                                {student ? (
                                    <div className="flex flex-col gap-4">
                                        <p className="break-words text-sm text-zinc-700">
                                            <span className="font-semibold text-zinc-900">{student.fullName || student.username}</span> ({student.email})
                                        </p>
                                        <PaymentPlanPicker value={plan} onChange={setPlan} />
                                        <div className="flex flex-wrap gap-2">
                                            <button
                                                type="button"
                                                disabled={busy}
                                                onClick={handleAddMember}
                                                className="rounded-full bg-lavender px-5 py-2.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50"
                                            >
                                                Dodaj u grupu
                                            </button>
                                            <button
                                                type="button"
                                                onClick={() => setStudent(null)}
                                                className="rounded-full border border-zinc-200 px-5 py-2.5 text-sm font-medium text-zinc-700 transition hover:bg-zinc-50"
                                            >
                                                Odustani
                                            </button>
                                        </div>
                                    </div>
                                ) : (
                                    <StudentSearch excludedIds={memberIds} onSelect={setStudent} />
                                )}
                            </div>
                        )}
                    </div>

                    <GroupHistory
                        key={`${data.id}-history`}
                        entityId={data.id}
                        actorName={(id) =>
                            id === user?.id ? "ti" : staff.data?.professors.find((p) => p.id === id)?.fullName ?? "administrator"
                        }
                    />
                </div>
            ) : null}
        </section>
    );
}
