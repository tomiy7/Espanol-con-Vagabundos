"use client";

// Napredak na kursu se cuva na serveru (Courses), pa je isti na svakom uredjaju.

import { useMemo, useState } from "react";
import { errorText } from "../../../components/PanelState";
import { useAsync } from "../../../hooks/useAsync";
import { useAuth } from "../../../hooks/useAuth";
import { ApiError } from "../../../lib/api/http";
import { getCourseProgress, setSectionCompleted } from "../../../lib/api/progress";

export type LessonProgressSummary = { completedCount: number; totalCount: number; percentage: number };
export type LessonSectionsMap = Record<string, string[]>;

// 100 samo kad je sve oznaceno, kao na serveru.
function summarize(sectionIds: string[], completed: Set<string>): LessonProgressSummary {
    const completedCount = sectionIds.filter((id) => completed.has(id)).length;
    const totalCount = sectionIds.length;

    return { completedCount, totalCount, percentage: totalCount > 0 ? Math.floor((completedCount / totalCount) * 100) : 0 };
}

async function loadProgress(courseId: string) {
    try {
        return await getCourseProgress(courseId);
    } catch (error) {
        // Nije upisan: nema napretka, a poruku o pristupu vec prikazuje strana.
        if (error instanceof ApiError && error.status === 403) return null;
        throw error;
    }
}

export function useLessonProgress(courseId: string, lessonSections: LessonSectionsMap) {
    const { user, loading: authLoading } = useAuth();
    // Osoblje nema upis, pa nema ni napredak.
    const canTrackProgress = user?.role === "student";
    const key = `${courseId}:${canTrackProgress ? user?.id : "-"}`;

    const progress = useAsync(() => (canTrackProgress ? loadProgress(courseId) : Promise.resolve(null)), key);
    // Izmene od ucitavanja strane; prikazuju se odmah, a vracaju ako ih server odbije.
    const [changes, setChanges] = useState<Record<string, boolean>>({});
    const [savingIds, setSavingIds] = useState<string[]>([]);
    const [saveError, setSaveError] = useState("");

    const completedSectionIds = useMemo(() => {
        const ids = new Set(progress.data?.completedSectionIds ?? []);

        for (const [id, completed] of Object.entries(changes)) {
            if (completed) ids.add(id);
            else ids.delete(id);
        }

        return [...ids];
    }, [progress.data, changes]);

    const { lessonProgressById, total } = useMemo(() => {
        const completed = new Set(completedSectionIds);

        return {
            lessonProgressById: Object.fromEntries(
                Object.entries(lessonSections).map(([id, sections]) => [id, summarize(sections, completed)])
            ) as Record<string, LessonProgressSummary>,
            total: summarize([...new Set(Object.values(lessonSections).flat())], completed),
        };
    }, [completedSectionIds, lessonSections]);

    async function markSection(sectionId: string, completed: boolean) {
        if (savingIds.includes(sectionId)) return;

        setSaveError("");
        setSavingIds((ids) => [...ids, sectionId]);
        setChanges((current) => ({ ...current, [sectionId]: completed }));

        try {
            await setSectionCompleted(sectionId, completed);
        } catch (error) {
            setChanges((current) => ({ ...current, [sectionId]: !completed }));
            setSaveError(`Napredak nije sačuvan. ${errorText(error, "Servis za kurseve")}`);
        } finally {
            setSavingIds((ids) => ids.filter((id) => id !== sectionId));
        }
    }

    return {
        completedSectionIds,
        lessonProgressById,
        ...total,
        completedLessonCount: Object.values(lessonProgressById).filter((p) => p.percentage === 100).length,
        totalLessonCount: Object.keys(lessonSections).length,
        loading: authLoading || (canTrackProgress && progress.loading && !progress.data),
        loadFailed: progress.error !== undefined && !progress.data,
        reload: progress.reload,
        courseCompletedAt: progress.data?.completedAt ?? null,
        canTrackProgress,
        savingIds,
        saveError,
        markSection,
    };
}
