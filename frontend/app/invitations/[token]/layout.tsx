import type { Metadata } from "next";
import type { ReactNode } from "react";

export const metadata: Metadata = {
    title: "Poziv za učenje u paru",
    robots: { index: false },
    // Token iz adrese ne sme da ode drugim sajtovima.
    referrer: "no-referrer",
};

export default function InvitationLayout({ children }: { children: ReactNode }) {
    return children;
}
