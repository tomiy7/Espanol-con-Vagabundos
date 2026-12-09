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
        <main className="flex min-h-[65vh] items-center justify-center bg-zinc-50 px-5 py-16">
            <section className="w-full max-w-xl rounded-3xl border border-zinc-100 bg-white p-8 text-center shadow-sm sm:p-12">
                <p className="mb-3 text-5xl font-bold text-[#b9a2f5]">{code}</p>

                <h1 className="mb-4 text-2xl font-semibold text-zinc-900 sm:text-3xl">{title}</h1>

                <p className="mb-8 text-zinc-600">{description}</p>

                <div className="flex flex-wrap justify-center gap-3">
                    {children}

                    <Link
                        href="/"
                        className="rounded-full bg-[#d8c6ff] px-6 py-3 font-medium text-zinc-900 transition hover:scale-[1.02] hover:shadow-md"
                    >
                        Na početnu
                    </Link>
                </div>
            </section>
        </main>
    );
}
