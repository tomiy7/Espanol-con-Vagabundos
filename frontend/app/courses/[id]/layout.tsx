import type { Metadata } from "next";
import type { ReactNode } from "react";
import { getCourse } from "../../../src/lib/api/courses";
import { TITLE_TEMPLATE } from "../../../src/lib/siteUrl";

// Naslov taba = ime kursa (dinamicki, nista hardkodirano)
export async function generateMetadata({
                                           params,
                                       }: {
    params: Promise<{ id: string }>;
}): Promise<Metadata> {
    const { id } = await params;

    try {
        const course = await getCourse(id);

        return { title: { default: course?.name ?? "Kurs", template: TITLE_TEMPLATE } };
    } catch {
        return { title: { default: "Kurs", template: TITLE_TEMPLATE } };
    }
}

export default function CourseLayout({ children }: { children: ReactNode }) {
    return <>{children}</>;
}
