"use client";

// Kupovina e-knjige na strani kursa. Cenu odredjuje server; ponovljen klik vraca istu uplatnicu.

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { useAuth } from "../../hooks/useAuth";
import { buyEbook, type EbookPayment } from "../../lib/api/payments";
import { formatAmount, paymentsErrorText } from "./labels";

export default function BuyEbook({ courseId }: { courseId: string }) {
    const router = useRouter();
    const { user, isAuthenticated, loading: authLoading } = useAuth();
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const [payment, setPayment] = useState<EbookPayment | null>(null);

    async function handleBuy() {
        if (!isAuthenticated) {
            router.push(`/login?next=${encodeURIComponent(`/courses/${courseId}`)}`);
            return;
        }

        setBusy(true);
        setError("");

        try {
            setPayment(await buyEbook(courseId, [user?.firstName, user?.lastName].filter(Boolean).join(" ")));
        } catch (err) {
            setError(paymentsErrorText(err));
        } finally {
            setBusy(false);
        }
    }

    if (payment) {
        return (
            <div role="status" className="mt-4 rounded-2xl bg-mist p-4 text-center">
                <p className="font-semibold text-zinc-900">Uplatnica je spremna</p>
                <p className="mt-1 text-sm leading-6 text-zinc-600">
                    Skeniraj QR kod u aplikaciji svoje banke ili preuzmi uplatnicu.
                </p>
                {/* eslint-disable-next-line @next/next/no-img-element -- base64 slika sa servera */}
                <img
                    src={`data:image/png;base64,${payment.qrCodeImageBase64}`}
                    alt="IPS QR kod za plaćanje"
                    className="mx-auto mt-4 h-48 w-48 rounded-xl bg-white p-2"
                />
                <p className="mt-4 font-semibold tabular-nums text-zinc-900">{formatAmount(payment.amount, payment.currency)}</p>
                <p className="mt-1 text-sm text-zinc-500">
                    Poziv na broj <span className="tabular-nums">{payment.referenceNumber}</span>
                </p>
                <a
                    href={`data:application/pdf;base64,${payment.uplatnicaPdfBase64}`}
                    download={`uplatnica-${payment.referenceNumber}.pdf`}
                    className="mt-4 block rounded-full border border-zinc-300 bg-white px-5 py-3 text-sm font-medium text-zinc-700 transition hover:bg-zinc-50"
                >
                    Preuzmi uplatnicu (PDF)
                </a>
                <Link href="/my-account#uplate" className="mt-3 inline-block text-sm font-semibold text-purple-700 hover:underline">
                    Moje uplate
                </Link>
            </div>
        );
    }

    return (
        <div className="mt-4">
            <button
                type="button"
                onClick={() => void handleBuy()}
                disabled={busy || authLoading}
                className="w-full rounded-full border border-zinc-300 bg-white px-6 py-3 text-sm font-semibold text-zinc-800 transition hover:bg-zinc-50 disabled:opacity-60"
            >
                {busy ? "Pravim uplatnicu..." : "Kupi samo e-book"}
            </button>
            {error && <p role="alert" className="mt-3 text-sm leading-6 text-red-600">{error}</p>}
        </div>
    );
}
