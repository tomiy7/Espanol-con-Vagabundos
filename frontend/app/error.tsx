"use client"; // Error boundary mora biti Client Component

import { useEffect } from "react";
import StatusPage from "../src/components/StatusPage";

// Neocekivana greska u nekoj stranici (Header i Footer ostaju).
// retry() ponovo ucitava podatke i iscrtava stranicu.

export default function Error({
    error,
    retry,
}: {
    error: Error & { digest?: string };
    retry: () => void;
}) {
    useEffect(() => {
        console.error(error);
    }, [error]);

    return (
        <StatusPage
            code="Ups!"
            title="Nešto nije u redu"
            description="Došlo je do greške pri učitavanju stranice. Pokušaj ponovo za nekoliko trenutaka."
        >
            <button
                type="button"
                onClick={() => retry()}
                className="rounded-full border border-zinc-300 px-6 py-3 font-medium text-zinc-900 transition hover:bg-zinc-50"
            >
                Pokušaj ponovo
            </button>
        </StatusPage>
    );
}
