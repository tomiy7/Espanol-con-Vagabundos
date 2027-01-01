"use client";

import { useState } from "react";
import { getPaymentSlip } from "../../lib/api/payments";
import { saveFile } from "../../lib/saveFile";

/** PDF trazi token u zaglavlju, pa obican link ne radi: fajl se preuzme i sacuva iz memorije. */
export default function SlipButton({
    paymentId,
    referenceNumber,
    onError,
}: {
    paymentId: string;
    referenceNumber: string;
    onError: (error: unknown) => void;
}) {
    const [busy, setBusy] = useState(false);

    async function handleClick() {
        setBusy(true);

        try {
            saveFile(await getPaymentSlip(paymentId), `uplatnica-${referenceNumber}.pdf`);
        } catch (error) {
            onError(error);
        } finally {
            setBusy(false);
        }
    }

    return (
        <button
            type="button"
            disabled={busy}
            onClick={() => void handleClick()}
            className="rounded-full bg-lavender px-4 py-2 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:opacity-50"
        >
            {busy ? "Pripremam..." : "Uplatnica (PDF)"}
        </button>
    );
}
