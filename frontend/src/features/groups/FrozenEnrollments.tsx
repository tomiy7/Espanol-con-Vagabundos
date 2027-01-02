"use client";

import Link from "next/link";
import { useAsync } from "../../hooks/useAsync";
import { getFrozenEnrollments } from "../../lib/api/groups";
import { formatDate } from "./labels";

/** Zamrznuti upisi, najduzi prvi. Kad ih nema, ne prikazuje nista. */
export default function FrozenEnrollments({ basePath }: { basePath: string }) {
    const frozen = useAsync(getFrozenEnrollments).data ?? [];

    if (frozen.length === 0) return null;

    return (
        <details open={frozen.some((e) => e.expired)} className="mt-8 rounded-3xl border border-zinc-200 bg-white p-6">
            <summary className="cursor-pointer text-sm font-semibold text-zinc-700">Zamrznuti upisi ({frozen.length})</summary>
            <ul className="mt-3 divide-y divide-zinc-100 text-sm">
                {frozen.map((e) => (
                    <li key={e.enrollmentId} className="flex flex-wrap items-center justify-between gap-2 py-3">
                        <span className="text-zinc-700">
                            <span className="font-medium text-zinc-900">{e.fullName ?? "Polaznik"}</span> · od {formatDate(e.frozenAt)} ({e.daysFrozen} dana)
                            {e.expired && <span className="ml-2 font-semibold text-red-700">prošlo je dozvoljeno vreme</span>}
                        </span>
                        {e.groupId && (
                            <Link href={`${basePath}/${e.groupId}`} className="font-semibold text-purple-700 hover:underline">Otvori grupu</Link>
                        )}
                    </li>
                ))}
            </ul>
        </details>
    );
}
