import { notFound } from "next/navigation";
import LessonAccordion from "./LessonAccordion";
import { getCourse, type CourseLessonItem } from "../../../../../src/lib/api/courses";
import PreviewBanner from "../../../../../src/components/PreviewBanner";
import { getPreviewSecret } from "../../../../../src/lib/preview";

export type Lesson = CourseLessonItem;

export default async function LessonPage({
                                             params,
                                             searchParams,
                                         }: {
    params: Promise<{ id: string; lessonId: string }>;
    searchParams: Promise<{ preview?: string }>;
}) {
    const { id, lessonId } = await params;
    const previewSecret = getPreviewSecret((await searchParams).preview);

    // Lista lekcija je javna (bez sadrzaja). Sadrzaj otvorene lekcije ucitava LessonAccordion
    // preko GET /courses/lessons/{id}, koji proverava upis i otkljucane lekcije.
    const course = await getCourse(id, previewSecret);
    const lessons = course?.lessons ?? [];

    if (!lessons.some((lesson) => lesson.id === lessonId)) {
        notFound();
    }

    return (
        <>
        {previewSecret && <PreviewBanner />}
        <main className="flex-1 bg-mist px-4 py-10 sm:px-6 sm:py-14">
            <div className="mx-auto w-full max-w-3xl">
                <h1 className="mb-2 text-3xl font-bold text-zinc-900 sm:text-4xl">
                    Lekcije
                </h1>

                <p className="mb-8 text-zinc-600">
                    Izaberi lekciju da pogledaš snimak i materijale.
                </p>

                <LessonAccordion
                    lessons={lessons}
                    courseId={id}
                    currentLessonId={lessonId}
                />
            </div>
        </main>
        </>
    );
}
