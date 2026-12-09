import { notFound } from "next/navigation";
import LessonAccordion from "./LessonAccordion";
import { getCourse, type CourseLessonItem } from "../../../../../src/lib/api/courses";

export type Lesson = CourseLessonItem;

export default async function LessonPage({
                                             params,
                                         }: {
    params: Promise<{ id: string; lessonId: string }>;
}) {
    const { id, lessonId } = await params;

    // Lista lekcija je javna (bez sadrzaja). Sadrzaj otvorene lekcije ucitava LessonAccordion
    // preko GET /courses/lessons/{id}, koji proverava upis i otkljucane lekcije.
    const course = await getCourse(id);
    const lessons = course?.lessons ?? [];

    if (!lessons.some((lesson) => lesson.id === lessonId)) {
        notFound();
    }

    return (
        <main className="min-h-screen flex-1 bg-zinc-50 px-4 py-10 sm:px-6 sm:py-14">
            <div className="mx-auto w-full max-w-3xl">
                <p className="mb-2 text-sm font-semibold uppercase tracking-widest text-purple-600">
                    Español con Vagabundos
                </p>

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
    );
}
