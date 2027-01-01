
"use client";

import { useMemo } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCourseAccess } from "../../../../../src/features/groups/useCourseAccess";
import CourseAccessBanner from "../../../../../src/features/groups/CourseAccessBanner";
import type { Lesson } from "./page";
import { useAsync } from "../../../../../src/hooks/useAsync";
import { getLesson, LESSON_ERROR, type LessonDetail } from "../../../../../src/lib/api/courses";
import { ApiError } from "../../../../../src/lib/api/http";
import {
    useLessonProgress,
    type LessonSectionsMap,
} from "../../../../../src/features/progress/hooks/useLessonProgress";
import { CheckIcon, ChevronDownIcon, LockIcon } from "../../../../../src/components/icons";
import { safeHtml } from "../../../../../src/lib/safeHtml";

type ListItem = {
    content: string;
    items?: ListItem[];
};

type Block = {
    type: string;
    data: {
        text?: string;
        items?: string[] | ListItem[];
        caption?: string;
        file?: { fileId: string };
    };
};

type SectionContent = { blocks?: Block[] } | null;

function getBlocks(content: unknown): Block[] {
    if (content && typeof content === "object" && Array.isArray((content as SectionContent)?.blocks)) {
        return (content as { blocks: Block[] }).blocks;
    }

    return [];
}

// Poruka za gresku servera pri ucitavanju sadrzaja lekcije.
function lessonErrorText(error: unknown): string {
    if (error instanceof ApiError) {
        if (error.status === 401) return "Prijavi se da bi video/la lekciju.";
        if (error.code === LESSON_ERROR.locked) return "Ova lekcija ti još nije otključana.";
        if (error.code === LESSON_ERROR.noAccess) return "Nemaš aktivan upis na ovaj kurs.";
        if (error.code === LESSON_ERROR.notFound) return "Lekcija ne postoji ili još nije objavljena.";
        if (error.code === LESSON_ERROR.unavailable) return "Pristup trenutno ne može da se proveri. Pokušaj ponovo za koji minut.";
    }

    return "Sadržaj nije učitan. Pokušaj ponovo.";
}

function getYouTubeEmbedUrl(url: string): string | null {
    try {
        const parsed = new URL(url);
        let videoId: string | null = null;

        if (parsed.hostname === "youtu.be") {
            videoId = parsed.pathname.slice(1);
        } else if (
            ["youtube.com", "www.youtube.com", "m.youtube.com"].includes(
                parsed.hostname
            )
        ) {
            if (parsed.pathname === "/watch") {
                videoId = parsed.searchParams.get("v");
            } else if (
                parsed.pathname.startsWith("/embed/") ||
                parsed.pathname.startsWith("/shorts/")
            ) {
                videoId = parsed.pathname.split("/")[2];
            }
        }

        return videoId
            ? `https://www.youtube.com/embed/${videoId}`
            : null;
    } catch {
        return null;
    }
}

// Editor.js cuva tekst kao HTML (&nbsp;, <b>, <i>...), pa ga ovako prikazujemo.
// HTML se uvek ciste kroz safeHtml (samo inline tagovi iz Editor.js-a).
function Html({ html, className }: { html?: string; className?: string }) {
    return (
        <span
            className={className}
            dangerouslySetInnerHTML={{ __html: safeHtml(html) }}
        />
    );
}

function renderBlocks(blocks: Block[] = []): React.ReactNode {
    return blocks.map((block, index) => {
        if (block.type === "paragraph") {
            return (
                <p key={index} className="mb-3">
                    <Html html={block.data.text} />
                </p>
            );
        }

        if (block.type === "header") {
            return (
                <h4 key={index} className="mb-2 mt-4 font-semibold">
                    <Html html={block.data.text} />
                </h4>
            );
        }

        if (block.type === "list" && Array.isArray(block.data.items)) {
            return (
                <ul key={index} className="mb-3 ml-5 list-disc">
                    {(block.data.items as string[]).map((item, i) => (
                        <li key={i}>
                            <Html html={item} />
                        </li>
                    ))}
                </ul>
            );
        }

        if (block.type === "nestedlist" && Array.isArray(block.data.items)) {
            const renderList = (items: ListItem[]): React.ReactNode => (
                <ul className="mb-3 ml-5 list-disc">
                    {items.map((item, i) => (
                        <li key={i}>
                            <Html html={item.content} />
                            {item.items?.length ? renderList(item.items) : null}
                        </li>
                    ))}
                </ul>
            );

            return (
                <div key={index}>
                    {renderList(block.data.items as ListItem[])}
                </div>
            );
        }

        if (block.type === "image" && block.data.file) {
            return (
                <figure key={index} className="my-4">
                    <img
                        src={`${process.env.NEXT_PUBLIC_DIRECTUS_URL}/assets/${block.data.file.fileId}`}
                        alt={block.data.caption || ""}
                        className="mx-auto max-w-full rounded-lg"
                    />
                    {block.data.caption && (
                        <figcaption className="mt-2 text-center text-sm text-zinc-500">
                            {block.data.caption}
                        </figcaption>
                    )}
                </figure>
            );
        }

        return null;
    });
}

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

// 1 bod, 2-4 boda, 5+ bodova (i 11-14 bodova).
function formatPoints(points: number) {
    const n = Math.abs(points) % 100;
    const last = n % 10;
    const word = n >= 11 && n <= 14 ? "bodova" : last === 1 ? "bod" : last >= 2 && last <= 4 ? "boda" : "bodova";

    return `${points} ${word}`;
}

export default function LessonAccordion({
                                            lessons,
                                            courseId,
                                            currentLessonId,
                                        }: {
    lessons: Lesson[];
    courseId: string;
    currentLessonId: string;
}) {
    const router = useRouter();

    // ID-jevi sekcija svih lekcija stizu uz listu lekcija (bez sadrzaja), za procenat napretka.
    const lessonSections = useMemo<LessonSectionsMap>(
        () => Object.fromEntries(lessons.map((lesson) => [lesson.id, lesson.sectionIds])),
        [lessons]
    );

    const {
        completedSectionIds,
        lessonProgressById,
        canTrackProgress,
        loadFailed,
        reload: reloadProgress,
        savingIds,
        saveError,
        markSection,
    } = useLessonProgress(courseId, lessonSections);

    const { state: accessState, isLocked, canSeeLessons } = useCourseAccess(courseId);

    const currentIndex = lessons.findIndex((lesson) => lesson.id === currentLessonId);
    // Sadrzaj trazimo tek kad znamo da je lekcija otkljucana; server svakako proverava pristup.
    const canLoadContent =
        accessState.kind !== "loading" && currentIndex >= 0 && !isLocked(currentIndex);

    const content = useAsync<LessonDetail | null>(
        () => (canLoadContent ? getLesson(currentLessonId) : Promise.resolve(null)),
        `${currentLessonId}:${canLoadContent}`
    );

    const lessonDetail = content.data?.id === currentLessonId ? content.data : null;
    const sections = lessonDetail?.sections ?? [];
    const tasks = [...(lessonDetail?.tasks ?? [])].sort((a, b) => a.order - b.order);
    const loading = canLoadContent && !lessonDetail && content.error === undefined;
    const error = content.error !== undefined ? lessonErrorText(content.error) : "";
    const recordingUrl = lessonDetail?.recordingUrl ?? null;

    function selectLesson(lesson: Lesson, locked: boolean) {
        if (!locked && lesson.id !== currentLessonId) {
            router.push(`/courses/${courseId}/lessons/${lesson.id}`);
        }
    }

    const currentLessonProgress = lessonProgressById[currentLessonId] ?? {
        completedCount: 0,
        totalCount: 0,
        percentage: 0,
    };

    if (!canSeeLessons) {
        return (
            <div className="flex flex-col gap-4">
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
            <CourseAccessBanner state={accessState} courseId={courseId} totalLessons={lessons.length} />

            {lessons.map((lesson, index) => {
                const isOpen = lesson.id === currentLessonId;
                const locked = isLocked(index);
                const progress = lessonProgressById[lesson.id] ?? {
                    completedCount: 0,
                    totalCount: 0,
                    percentage: 0,
                };
                const isCompleted = progress.totalCount > 0 && progress.percentage === 100;
                const embedUrl = isOpen && recordingUrl
                    ? getYouTubeEmbedUrl(recordingUrl)
                    : null;

                return (
                    <article
                        key={lesson.id}
                        className={`overflow-hidden rounded-2xl border bg-white ${
                            isOpen
                                ? "border-purple-300 shadow-sm"
                                : "border-zinc-200"
                        }`}
                    >
                        <button
                            type="button"
                            onClick={() => selectLesson(lesson, locked)}
                            disabled={locked && !isOpen}
                            aria-expanded={isOpen}
                            className="flex w-full items-center gap-4 p-4 text-left transition hover:bg-purple-50/50 sm:p-5"
                        >
                            <span className={`flex h-11 w-11 shrink-0 items-center justify-center rounded-xl font-semibold ${
                                isCompleted
                                    ? "bg-emerald-100 text-emerald-800"
                                    : "bg-purple-100 text-purple-800"
                            }`}>
                                {locked ? <LockIcon className="h-5 w-5" /> : isCompleted ? <CheckIcon className="h-5 w-5" /> : lesson.order}
                            </span>

                            <span className={`min-w-0 flex-1 font-medium ${locked ? "text-zinc-500" : "text-zinc-900"}`}>
                                {lesson.title}
                            </span>

                            <span className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-semibold tabular-nums ${
                                isCompleted
                                    ? "bg-emerald-50 text-emerald-700"
                                    : progress.percentage > 0
                                        ? "bg-purple-50 text-purple-700"
                                        : "bg-zinc-100 text-zinc-600"
                            }`}>
                                {loading ? "..." : `${progress.percentage}%`}
                            </span>

                            <ChevronDownIcon className={`h-5 w-5 shrink-0 text-zinc-500 transition-transform ${isOpen ? "rotate-180" : ""}`} />
                        </button>

                        {isOpen && locked && (
                            <div className="border-t border-zinc-100 p-4 sm:p-6">
                                <div className="flex flex-col items-center rounded-xl border border-dashed border-purple-300 bg-purple-50 px-6 py-10 text-center">
                                    <LockIcon className="mb-3 h-8 w-8 text-purple-700" />
                                    <p className="font-semibold text-zinc-900">Ova lekcija ti još nije dostupna</p>
                                    <p className="mt-2 max-w-md text-sm text-zinc-600">
                                        Lekcije se otključavaju po tri nedeljno od početka tvoje grupe.
                                    </p>
                                    <Link
                                        href={`/courses/${courseId}`}
                                        className="mt-5 rounded-full bg-purple-600 px-5 py-2.5 text-sm font-semibold text-white transition hover:bg-purple-700"
                                    >
                                        Nazad na kurs
                                    </Link>
                                </div>
                            </div>
                        )}

                        {isOpen && !locked && (
                            <div className="border-t border-zinc-100 p-4 sm:p-6">
                                {loading || error ? null : recordingUrl ? (
                                    embedUrl ? (
                                        <div className="mb-6 aspect-video overflow-hidden rounded-xl bg-black">
                                            <iframe
                                                src={embedUrl}
                                                title={lesson.title}
                                                loading="lazy"
                                                className="h-full w-full"
                                                allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share"
                                                allowFullScreen
                                            />
                                        </div>
                                    ) : (
                                        <a
                                            href={recordingUrl}
                                            target="_blank"
                                            rel="noopener noreferrer"
                                            className="mb-6 inline-block text-purple-700 underline"
                                        >
                                            Pogledaj snimak lekcije
                                        </a>
                                    )
                                ) : (
                                    <div className="mb-6 flex aspect-video flex-col items-center justify-center rounded-xl border border-dashed border-purple-300 bg-purple-50 text-center">
                                        <span className="mb-3 text-3xl">▶</span>
                                        <p className="font-medium text-zinc-800">
                                            Snimak uskoro stiže
                                        </p>
                                        <p className="mt-2 text-sm text-zinc-500">
                                            Video lekcija će biti dostupna ovde.
                                        </p>
                                    </div>
                                )}

                                {(loadFailed || saveError) && (
                                    <p role="alert" className="mb-5 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
                                        {saveError || "Napredak nije učitan."}
                                        {loadFailed && (
                                            <button type="button" onClick={reloadProgress} className="ml-2 font-semibold underline">Pokušaj ponovo</button>
                                        )}
                                    </p>
                                )}

                                {canTrackProgress && <div className="mb-5 rounded-xl bg-purple-50 p-4">
                                    <div className="mb-2 flex items-center justify-between gap-3">
                                        <p className="text-sm font-semibold text-zinc-900">
                                            Progres ove lekcije
                                        </p>
                                        <p className="text-sm font-semibold text-purple-700 tabular-nums">
                                            {currentLessonProgress.percentage}%
                                        </p>
                                    </div>
                                    <ProgressBar percentage={currentLessonProgress.percentage} />
                                    <p className="mt-2 text-xs text-zinc-600">
                                        {currentLessonProgress.completedCount} od {currentLessonProgress.totalCount} sekcija završeno
                                    </p>
                                </div>}

                                {loading && (
                                    <p className="py-4 text-sm text-zinc-500">
                                        Učitavanje sadržaja...
                                    </p>
                                )}

                                {error && (
                                    <div className="py-4 text-sm text-red-600">
                                        <p>{error}</p>
                                        <button
                                            type="button"
                                            onClick={content.reload}
                                            className="mt-2 font-semibold underline"
                                        >
                                            Pokušaj ponovo
                                        </button>
                                    </div>
                                )}

                                {!loading && !error && (
                                    <div className="flex flex-col gap-5 text-zinc-700">
                                        {sections.map((section) => {
                                            const isSectionCompleted = completedSectionIds.includes(String(section.id));

                                            return (
                                                <section
                                                    key={section.id}
                                                    className="rounded-xl border border-zinc-200 p-4 sm:p-5"
                                                >
                                                    <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                                                        <h3 className="text-lg font-semibold text-zinc-900">
                                                            {section.title}
                                                        </h3>
                                                        <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${
                                                            isSectionCompleted
                                                                ? "bg-emerald-50 text-emerald-700"
                                                                : "bg-zinc-100 text-zinc-600"
                                                        }`}>
                                                            {isSectionCompleted ? "Završena" : "Nije završena"}
                                                        </span>
                                                    </div>

                                                    {renderBlocks(getBlocks(section.content))}

                                                    {canTrackProgress && !loadFailed && (
                                                        <button
                                                            type="button"
                                                            disabled={savingIds.includes(String(section.id))}
                                                            onClick={() => void markSection(String(section.id), !isSectionCompleted)}
                                                            className={`mt-3 rounded-full px-4 py-2 text-sm font-semibold transition focus:outline-none focus:ring-2 focus:ring-purple-500 focus:ring-offset-2 ${
                                                                isSectionCompleted
                                                                    ? "border border-zinc-300 text-zinc-700 hover:bg-zinc-50"
                                                                    : "bg-purple-600 text-white hover:bg-purple-700"
                                                            }`}
                                                        >
                                                            {isSectionCompleted
                                                                ? "Vrati sekciju na nezavršeno"
                                                                : "Označi sekciju kao završenu"}
                                                        </button>
                                                    )}
                                                </section>
                                            );
                                        })}

                                        {sections.length === 0 && (
                                            <p className="text-sm text-zinc-500">
                                                Sadržaj lekcije biće uskoro dostupan.
                                            </p>
                                        )}

                                        {tasks.length > 0 && (
                                            <section className="rounded-xl bg-sun/60 p-4 sm:p-5">
                                                <h3 className="text-lg font-semibold text-zinc-900">Zadaci za vežbu</h3>
                                                <p className="mt-1 text-sm text-zinc-600">
                                                    Uradi ih pre sledećeg časa, odgovore prolazimo zajedno.
                                                </p>
                                                <ol className="mt-4 list-decimal space-y-3 pl-5 marker:font-semibold marker:text-zinc-900">
                                                    {tasks.map((task) => (
                                                        <li key={task.id} className="pl-1">
                                                            <span className="text-zinc-800">{task.question}</span>
                                                            {task.points > 0 && (
                                                                <span className="ml-2 whitespace-nowrap text-sm text-zinc-500">
                                                                    ({formatPoints(task.points)})
                                                                </span>
                                                            )}
                                                        </li>
                                                    ))}
                                                </ol>
                                            </section>
                                        )}
                                    </div>
                                )}
                            </div>
                        )}
                    </article>
                );
            })}
        </div>
    );
}
