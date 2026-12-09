import type { ReactNode } from "react";

// Podaci o vlasniku sajta za pravne stranice.
// TODO pre pustanja: popuniti stvarnim podacima (zakon trazi da budu vidljivi).
export const OWNER = {
    name: "[Ime i prezime / naziv preduzetnika]",
    address: "[Adresa sedišta]",
    pib: "[PIB]",
    mb: "[Matični broj]",
    email: "[kontakt email]",
} as const;

export const LEGAL_UPDATED_AT = "5. decembar 2026.";

export function LegalPage({ title, children }: { title: string; children: ReactNode }) {
    return (
        <main className="bg-zinc-50 px-5 py-14 sm:py-20">
            <article className="mx-auto max-w-3xl rounded-3xl border border-zinc-100 bg-white p-7 shadow-sm sm:p-12">
                <h1 className="text-3xl font-semibold text-zinc-900 sm:text-4xl">{title}</h1>

                <p className="mt-3 text-sm text-zinc-500">Poslednja izmena: {LEGAL_UPDATED_AT}</p>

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
        <ul className="list-disc space-y-1 pl-6">
            {items.map((item, index) => (
                <li key={index}>{item}</li>
            ))}
        </ul>
    );
}
