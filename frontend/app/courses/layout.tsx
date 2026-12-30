import type { Metadata } from "next";
import type { ReactNode } from "react";
import { TITLE_TEMPLATE } from "../../src/lib/siteUrl";

export const metadata: Metadata = {
    // Naslov bez template-a ponistava sablon iz glavnog layout-a za sve podstrane.
    title: { default: "Kursevi", template: TITLE_TEMPLATE },
};

export default function CoursesLayout({ children }: { children: ReactNode }) {
    return <>{children}</>;
}