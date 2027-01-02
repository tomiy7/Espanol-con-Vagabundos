"use client";

import { useState } from "react";
import { downloadEbook } from "../../lib/api/courses";
import { saveFile } from "../../lib/saveFile";
import { paymentsErrorText } from "./labels";

export default function EbookDownload({ courseId, className = "" }: { courseId: string; className?: string }) {
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");

    async function handleClick() {
        setBusy(true);
        setError("");

        try {
            saveFile(await downloadEbook(courseId), "e-knjiga.pdf");
        } catch (err) {
            setError(paymentsErrorText(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className={className}>
            <button
                type="button"
                disabled={busy}
                onClick={() => void handleClick()}
                className="rounded-full bg-lavender px-5 py-2.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50"
            >
                {busy ? "Preuzimam..." : "Preuzmi e-knjigu"}
            </button>
            {error && <p role="alert" className="mt-2 text-sm leading-6 text-red-600">{error}</p>}
        </div>
    );
}
