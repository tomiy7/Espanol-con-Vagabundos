
"use client";

import { useMemo } from "react";
import Link from "next/link";
import type { Lesson } from "./page";
import {
    useLessonProgress,
    type LessonSectionsMap,
} from "../../../src/features/progress/hooks/useLessonProgress";
import { useCourseAccess } from "../../../src/features/groups/useCourseAccess";
import CourseAccessBanner from "../../../src/features/groups/CourseAccessBanner";
import { CheckIcon, ChevronRightIcon, LockIcon } from "../../../src/components/icons";

function ProgressBar({ percentage }: { percentage: number }) {
    return (
        <div
            className="h-2 overflow-hidden rounded-full bg-purple-100"
            role="progressbar"
            aria-label="Progres"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={percentage}
        >
            <div
                className="h-full rounded-full bg-purple-600 transition-all duration-300"
                style={{ width: `${percentage}%` }}
            />
        </div>
    );
}

export default function CourseLessonsList({
                                              lessons,
                                              courseId,
                                              linkQuery = "",
                                          }: {
    lessons: Lesson[];
    courseId: string;
    // "?preview=..." u pregledu iz Directusa, da linkovi ka lekcijama ostanu u pregledu.
    linkQuery?: string;
}) {
    // ID-jevi sekcija stizu uz listu lekcija (GET /courses/{id}), bez sadrzaja.
    const lessonSections = useMemo<LessonSectionsMap>(
        () => Object.fromEntries(lessons.map((lesson) => [lesson.id, lesson.sectionIds])),
        [lessons]
    );

    const {
        lessonProgressById,
        completedCount,
        totalCount,
        percentage,
        completedLessonCount,
        totalLessonCount,
        loading,
        loadFailed,
        reload,
        courseCompletedAt,
        canTrackProgress,
    } = useLessonProgress(courseId, lessonSections);

    const isLoading = loading;
    const { state: accessState, isLocked, canSeeLessons } = useCourseAccess(courseId);

    if (!canSeeLessons) {
        return (
            <div className="flex flex-col gap-4">
                <h2 className="mb-0 mt-2 text-2xl font-semibold text-zinc-900">
                    Šta te očekuje na kursu?
                </h2>

                {accessState.kind === "loading" && <p className="text-sm text-zinc-500">Učitavanje…</p>}
                {accessState.kind === "error" && (
                    <p className="text-sm text-zinc-500">Pristup lekcijama trenutno ne može da se proveri. Osveži stranicu.</p>
                )}
                <CourseAccessBanner state={accessState} courseId={courseId} totalLessons={lessons.length} />
            </div>
        );
    }

    return (
        <div className="flex flex-col gap-4">

            {/* UKUPAN PROGRES KURSA */}
            {canTrackProgress && <div className="rounded-2xl border border-purple-100 bg-white p-4 sm:p-5">
                <div className="mb-2 flex items-center justify-between gap-3">
                    <p className="font-semibold text-zinc-900">
                        Tvoj napredak na kursu
                    </p>

                    <p className="text-sm font-semibold text-purple-700">
                        {isLoading ? "..." : `${percentage}%`}
                    </p>
                </div>

                <ProgressBar percentage={percentage} />

                <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-xs text-zinc-500">
                    <span>
                        {isLoading
                            ? "Učitavanje progresa..."
                            : `${completedCount} od ${totalCount} sekcija završeno`}
                    </span>

                    <span>
                        {isLoading
                            ? ""
                            : `${completedLessonCount} od ${totalLessonCount} lekcija završeno`}
                    </span>
                </div>

                {loadFailed && (
                    <p role="alert" className="mt-3 text-sm text-red-700">
                        Napredak nije učitan.
                        <button type="button" onClick={reload} className="ml-2 font-semibold underline">Pokušaj ponovo</button>
                    </p>
                )}

                {courseCompletedAt && (
                    <p className="mt-3 text-sm font-semibold text-emerald-700">Bravo! Kurs je uspešno završen.</p>
                )}
            </div>}

            <h2 className="mb-0 mt-2 text-2xl font-semibold text-zinc-900">
                Šta te očekuje na kursu?
            </h2>

            <CourseAccessBanner state={accessState} courseId={courseId} totalLessons={lessons.length} />

            {/* POJEDINAČNI PROGRES LEKCIJA */}
            {lessons.map((lesson, index) => {
                const progress = lessonProgressById[lesson.id] ?? {
                    completedCount: 0,
                    totalCount: 0,
                    percentage: 0,
                };

                const isCompleted =
                    progress.totalCount > 0 &&
                    progress.percentage === 100;

                if (isLocked(index)) {
                    return (
                        <div
                            key={lesson.id}
                            aria-disabled="true"
                            className="flex items-center gap-4 rounded-2xl border border-zinc-200 bg-zinc-50 p-4 sm:p-5"
                        >
                            <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-zinc-200 font-semibold text-zinc-500">
                                {lesson.order}
                            </span>
                            <span className="min-w-0 flex-1 font-medium text-zinc-500">{lesson.title}</span>
                            <LockIcon className="h-5 w-5 shrink-0 text-zinc-500" />
                            <span className="sr-only">Zaključano</span>
                        </div>
                    );
                }

                return (
                    <Link
                        key={lesson.id}
                        href={`/courses/${courseId}/lessons/${lesson.id}${linkQuery}`}
                        className="group flex items-center gap-4 rounded-2xl border border-zinc-200 bg-white p-4 transition hover:border-purple-300 hover:shadow-sm sm:p-5"
                    >
                        <span
                            className={`flex h-11 w-11 shrink-0 items-center justify-center rounded-xl font-semibold ${
                                isCompleted
                                    ? "bg-emerald-100 text-emerald-800"
                                    : "bg-purple-100 text-purple-800"
                            }`}
                        >
                            {isCompleted ? <CheckIcon className="h-5 w-5" /> : lesson.order}
                        </span>

                        <span className="min-w-0 flex-1">
                            <span className="flex flex-wrap items-center gap-2">
                                <span className="font-medium text-zinc-900">
                                    {lesson.title}
                                </span>

                                <span
                                    className={`rounded-full px-2 py-0.5 text-xs font-semibold ${
                                        isCompleted
                                            ? "bg-emerald-50 text-emerald-700"
                                            : "bg-purple-50 text-purple-700"
                                    }`}
                                >
                                    {isLoading
                                        ? "..."
                                        : `${progress.percentage}%`}
                                </span>
                            </span>

                            <span className="mt-2 block">
                                <ProgressBar
                                    percentage={progress.percentage}
                                />
                            </span>

                            <span className="mt-1 block text-xs text-zinc-500">
                                {isLoading
                                    ? "Učitavanje..."
                                    : `${progress.completedCount} od ${progress.totalCount} sekcija`}
                            </span>
                        </span>

                        <ChevronRightIcon className="h-5 w-5 shrink-0 text-zinc-500 transition group-hover:text-purple-700" />
                    </Link>
                );
            })}
        </div>
    );
}
