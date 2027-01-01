"use client";

import { useEffect, useState } from "react";
import { errorText } from "../../components/PanelState";
import { searchStudents, STUDENT_SEARCH_MAX, STUDENT_SEARCH_MIN, type StudentSearchResult } from "../../lib/api/auth";

type Result = { query: string; students: StudentSearchResult[]; error: string };

/** Pretraga ucenika na serveru, 300 ms posle poslednjeg slova. */
export default function StudentSearch({
    excludedIds,
    onSelect,
}: {
    excludedIds: Set<string>;
    onSelect: (student: StudentSearchResult) => void;
}) {
    const [text, setText] = useState("");
    const [result, setResult] = useState<Result | null>(null);
    const query = text.trim();
    const longEnough = query.length >= STUDENT_SEARCH_MIN;

    useEffect(() => {
        if (!longEnough) return;

        let active = true;
        const timer = setTimeout(() => {
            searchStudents(query).then(
                (students) => active && setResult({ query, students, error: "" }),
                (error: unknown) => active && setResult({ query, students: [], error: errorText(error, "Servis za naloge") })
            );
        }, 300);

        return () => {
            active = false;
            clearTimeout(timer);
        };
    }, [query, longEnough]);

    // Odgovor za stariji tekst se ne prikazuje.
    const current = longEnough && result?.query === query ? result : null;
    const students = current?.students.filter((student) => !excludedIds.has(student.id)) ?? [];

    return (
        <div>
            <label htmlFor="student-search" className="text-sm font-medium text-zinc-700">Pronađi polaznika</label>
            <input
                id="student-search"
                type="search"
                value={text}
                maxLength={STUDENT_SEARCH_MAX}
                onChange={(event) => setText(event.target.value)}
                placeholder="Ime, korisničko ime ili mejl"
                className="mt-1.5 w-full rounded-xl border border-zinc-200 bg-white px-3 py-2.5 text-sm text-zinc-900 outline-none focus:border-purple-400 focus:ring-2 focus:ring-purple-100"
            />
            <div aria-live="polite" className="mt-2 text-sm text-zinc-500">
                {query && !longEnough && `Unesi bar ${STUDENT_SEARCH_MIN} znaka.`}
                {longEnough && !current && "Tražim..."}
                {current?.error && <span className="text-red-600">{current.error}</span>}
                {current && !current.error && students.length === 0 && "Nema polaznika koji odgovara pretrazi."}
            </div>
            {students.length > 0 && (
                <ul className="mt-2 max-h-72 divide-y divide-zinc-100 overflow-y-auto rounded-xl border border-zinc-200">
                    {students.map((student) => (
                        <li key={student.id}>
                            <button
                                type="button"
                                onClick={() => {
                                    onSelect(student);
                                    setText("");
                                }}
                                className="w-full px-3 py-2.5 text-left text-sm transition hover:bg-purple-50"
                            >
                                <span className="block break-words font-medium text-zinc-900">{student.fullName || student.username}</span>
                                <span className="block break-all text-zinc-500">{student.email}</span>
                            </button>
                        </li>
                    ))}
                </ul>
            )}
        </div>
    );
}
