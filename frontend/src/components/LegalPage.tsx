import type { ReactNode } from "react";

// Podaci o vlasniku sajta za pravne stranice.
// TODO pre pustanja: upisati stvarne podatke (zakon trazi da budu vidljivi) i staviti OWNER_IS_SAMPLE na false.
// Dok je true, na pravnim stranama pise da su podaci samo primer.
const OWNER_IS_SAMPLE: boolean = true;

export const OWNER = {
    name: "Español con Vagabundos",
    address: "Primer ulice 1, 11000 Beograd",
    pib: "000000000",
    mb: "00000000",
    email: "kontakt@example.com",
} as const;

export const LEGAL_UPDATED_AT = "5. decembar 2026.";

export function LegalPage({ title, children }: { title: string; children: ReactNode }) {
    return (
        <main className="flex-1 bg-mist px-4 py-10 sm:px-6 sm:py-20">
            <article className="mx-auto max-w-3xl sm:rounded-3xl sm:border sm:border-zinc-200 sm:bg-white sm:p-12">
                <h1 className="text-3xl font-semibold text-zinc-900 sm:text-4xl">{title}</h1>

                <p className="mt-3 text-sm text-zinc-500">Poslednja izmena: {LEGAL_UPDATED_AT}</p>

                {OWNER_IS_SAMPLE && (
                    <p className="mt-4 rounded-xl border border-zinc-200 bg-mist px-4 py-3 text-sm text-zinc-700">
                        Demo verzija sajta: podaci o vlasniku i kontakt email na ovoj strani su samo primer.
                    </p>
                )}

                <div className="mt-8 space-y-4 leading-7 text-zinc-700">{children}</div>
            </article>
        </main>
    );
}

export function LegalSection({ title, children }: { title: string; children: ReactNode }) {
    return (
        <section className="space-y-3 pt-4">
            <h2 className="text-xl font-semibold text-zinc-900">{title}</h2>
            {children}
        </section>
    );
}

export function LegalList({ items }: { items: ReactNode[] }) {
    return (
        <ul className="list-disc space-y-1 pl-5 marker:text-purple-400">
            {items.map((item, index) => (
                <li key={index}>{item}</li>
            ))}
        </ul>
    );
}
