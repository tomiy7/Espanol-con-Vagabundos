import Link from "next/link";
import type { ReactNode } from "react";

// Zajednicki izgled za 404 i stranicu greske.

export default function StatusPage({
    code,
    title,
    description,
    children,
}: {
    code: string;
    title: string;
    description: string;
    children?: ReactNode;
}) {
    return (
        <main className="flex flex-1 items-center justify-center bg-mist px-5 py-16">
            <section className="w-full max-w-lg text-center">
                <p aria-hidden="true" className="mb-2 font-brand text-[120px] leading-none text-ink sm:text-[160px]">{code}</p>

                <h1 className="mb-4 text-2xl font-semibold text-zinc-900 sm:text-3xl">{title}</h1>

                <p className="mx-auto mb-8 max-w-md text-zinc-700">{description}</p>

                <div className="flex flex-wrap justify-center gap-3">
                    {children}

                    <Link
                        href="/"
                        className="rounded-full bg-zinc-900 px-6 py-3 font-medium text-white transition hover:bg-zinc-700"
                    >
                        Na početnu
                    </Link>
                </div>
            </section>
        </main>
    );
}
