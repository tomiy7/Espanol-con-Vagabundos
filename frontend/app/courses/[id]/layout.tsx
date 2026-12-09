import type { Metadata } from "next";
import type { ReactNode } from "react";
import { getCourse } from "../../../src/lib/api/courses";

// Naslov taba = ime kursa (dinamicki, nista hardkodirano)
export async function generateMetadata({
                                           params,
                                       }: {
    params: Promise<{ id: string }>;
}): Promise<Metadata> {
    const { id } = await params;

    try {
        const course = await getCourse(id);

        return { title: course?.name ?? "Kurs" };
    } catch {
        return { title: "Kurs" };
    }
}

export default function CourseLayout({ children }: { children: ReactNode }) {
    return <>{children}</>;
}
