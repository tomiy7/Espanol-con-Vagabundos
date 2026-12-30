
"use client";

import { useEffect, useRef, useState } from "react";
import ContactForm from "./ContactForm";
import { CloseIcon } from "../src/components/icons";

const FOCUSABLE =
    'a[href], button:not(:disabled), input:not([tabindex="-1"]):not(:disabled), textarea:not(:disabled)';

export default function ContactDialog() {
    const [isOpen, setIsOpen] = useState(false);
    const dialogRef = useRef<HTMLDivElement>(null);
    const triggerRef = useRef<HTMLButtonElement>(null);

    useEffect(() => {
        if (!isOpen) return;

        const trigger = triggerRef.current;

        function handleKey(event: KeyboardEvent) {
            if (event.key === "Escape") {
                setIsOpen(false);
                return;
            }

            if (event.key !== "Tab" || !dialogRef.current) return;

            // Tab kruzi samo kroz modal. Fokus pomeramo sami, jer Safari Tabom preskace dugmad.
            event.preventDefault();

            const items = [...dialogRef.current.querySelectorAll<HTMLElement>(FOCUSABLE)];
            const index = items.indexOf(document.activeElement as HTMLElement);
            const next = event.shiftKey
                ? (index <= 0 ? items.length : index) - 1
                : (index + 1) % items.length;

            items[next]?.focus();
        }

        dialogRef.current?.focus();
        document.addEventListener("keydown", handleKey);
        document.body.style.overflow = "hidden";

        return () => {
            document.removeEventListener("keydown", handleKey);
            document.body.style.overflow = "";
            trigger?.focus();
        };
    }, [isOpen]);

    return (
        <>
            <span className="text-sm text-zinc-800">
                Imaš pitanje za nas?{" "}
                <button
                    ref={triggerRef}
                    type="button"
                    onClick={() => setIsOpen(true)}
                    className="font-semibold underline underline-offset-4 transition hover:text-zinc-950"
                >
                    Kontaktiraj nas.
                </button>
            </span>

            {isOpen && (
                <div
                    className="fixed inset-0 z-[100] flex items-center justify-center bg-zinc-950/60 px-4 py-6 backdrop-blur-sm"
                    onMouseDown={(event) => {
                        if (event.target === event.currentTarget) {
                            setIsOpen(false);
                        }
                    }}
                >
                    <div
                        ref={dialogRef}
                        tabIndex={-1}
                        role="dialog"
                        aria-modal="true"
                        aria-labelledby="contact-title"
                        className="relative max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-3xl bg-lavender p-7 shadow-2xl outline-none sm:p-9"
                    >
                        <button
                            type="button"
                            onClick={() => setIsOpen(false)}
                            aria-label="Zatvori"
                            className="absolute right-5 top-5 flex h-9 w-9 items-center justify-center rounded-full bg-white text-zinc-700 transition hover:bg-sun"
                        >
                            <CloseIcon className="h-5 w-5" />
                        </button>

                        <div className="mb-6 pr-8">
                            <h2
                                id="contact-title"
                                className="text-2xl font-bold text-zinc-900"
                            >
                                Imaš pitanje za nas?
                            </h2>

                            <p className="mt-2 text-sm leading-6 text-zinc-700">
                                Popuni formu i javićemo ti se u najkraćem roku.
                            </p>
                        </div>

                        <ContactForm />
                    </div>
                </div>
            )}
        </>
    );
}
