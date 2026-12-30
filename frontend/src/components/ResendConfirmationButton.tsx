"use client";

import { useState } from "react";
import { authErrorText, resendConfirmation } from "../lib/api/auth";
import { isValidEmail } from "../lib/auth/email";

// "Posalji ponovo" za mejl potvrde. Backend uvek vraca 200 i salje najvise jedan mejl u minutu.
export function ResendConfirmationButton({ email }: { email: string }) {
    const [status, setStatus] = useState<"idle" | "sending" | "sent" | "error">("idle");
    const [error, setError] = useState("");

    async function handleClick() {
        if (!email.trim()) {
            setStatus("error");
            setError("Upiši email adresu sa kojom si se registrovao/la.");
            return;
        }

        if (!isValidEmail(email.trim())) {
            setStatus("error");
            setError("Upiši ispravnu email adresu.");
            return;
        }

        setStatus("sending");
        setError("");

        try {
            await resendConfirmation(email.trim());
            setStatus("sent");
        } catch (err) {
            setStatus("error");
            setError(authErrorText(err));
        }
    }

    return (
        <div className="flex flex-col gap-2 text-sm">
            <button
                type="button"
                onClick={handleClick}
                disabled={status === "sending"}
                className="self-start font-semibold text-zinc-900 underline decoration-lavender decoration-2 underline-offset-4 transition hover:text-zinc-600 disabled:opacity-50"
            >
                {status === "sending" ? "Šaljem..." : "Pošalji ponovo mejl za potvrdu"}
            </button>

            {status === "sent" && (
                <p role="status" className="text-green-700">
                    Poslali smo novi link. Proveri inbox (i spam). Novi link poništava stari.
                </p>
            )}

            {status === "error" && error && (
                <p role="alert" className="text-red-600">
                    {error}
                </p>
            )}
        </div>
    );
}
