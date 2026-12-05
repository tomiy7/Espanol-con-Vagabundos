import type { Metadata } from "next";
import type { ReactNode } from "react";

export const metadata: Metadata = {
    title: "Potvrda mejla",
};

export default function VerifyEmailLayout({ children }: { children: ReactNode }) {
    return <>{children}</>;
}
