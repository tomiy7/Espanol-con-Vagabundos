import type { Metadata } from "next";
import type { ReactNode } from "react";
import { getCourse } from "../../../../../src/lib/api/courses";

// Naslov taba = naslov lekcije (dinamicki, nista hardkodirano)
export async function generateMetadata({
                                           params,
                                       }: {
    params: Promise<{ id: string; lessonId: string }>;
}): Promise<Metadata> {
    const { id, lessonId } = await params;

    try {
        const course = await getCourse(id);
        const lesson = course?.lessons.find((item) => item.id === lessonId);

        return { title: lesson?.title ?? "Lekcija" };
    } catch {
        return { title: "Lekcija" };
    }
}

export default function LessonLayout({ children }: { children: ReactNode }) {
    return <>{children}</>;
}
