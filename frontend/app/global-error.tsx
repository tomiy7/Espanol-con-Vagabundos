"use client"; // Greska u samom root layout-u: mora imati svoj <html> i <body>

import "./globals.css";

export default function GlobalError({ retry }: { error: Error & { digest?: string }; retry: () => void }) {
    return (
        <html lang="sr">
            <body className="flex min-h-screen items-center justify-center bg-zinc-50 px-5 font-sans">
                <title>Greška | Español con Vagabundos</title>

                <section className="w-full max-w-xl rounded-3xl border border-zinc-100 bg-white p-8 text-center shadow-sm sm:p-12">
                    <h1 className="mb-4 text-2xl font-semibold text-zinc-900">Nešto nije u redu</h1>

                    <p className="mb-8 text-zinc-600">Sajt trenutno ne može da se učita. Pokušaj ponovo za nekoliko trenutaka.</p>

                    <button
                        type="button"
                        onClick={() => retry()}
                        className="rounded-full bg-[#d8c6ff] px-6 py-3 font-medium text-zinc-900"
                    >
                        Pokušaj ponovo
                    </button>
                </section>
            </body>
        </html>
    );
}
