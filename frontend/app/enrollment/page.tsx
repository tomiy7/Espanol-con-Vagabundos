"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useEffect, useMemo, useState } from "react";
import GroupPicker from "../../src/features/groups/GroupPicker";
import { coursePriceLabel, formatRsd, getCourses, type CourseListItem } from "../../src/lib/api/courses";
import { ArrowLeftIcon, CheckIcon } from "../../src/components/icons";
import ContactForm from "../ContactForm";
import { useAuth } from "../../src/hooks/useAuth";
import { isValidEmail } from "../../src/lib/auth/email";

type Course = CourseListItem;

type EnrollmentType = "individual" | "pair" | "group";

const enrollmentOptions: {
    id: EnrollmentType;
    title: string;
    subtitle: string;
    description: string;
}[] = [
    {
        id: "individual",
        title: "Individualno",
        subtitle: "Časovi jedan na jedan",
        description: "Učiš svojim tempom, uz profesora i termine prilagođene individualnoj nastavi.",
    },
    {
        id: "pair",
        title: "U paru",
        subtitle: "Uči sa prijateljem",
        description: "Prijavi se zajedno sa osobom sa kojom želiš da pohađaš kurs.",
    },
    {
        id: "group",
        title: "Grupno",
        subtitle: "Uči sa drugim polaznicima",
        description: "Izaberi grupu koja ti odgovara ili iskaži interesovanje za formiranje nove grupe.",
    },
];

function EnrollmentContent() {
    const searchParams = useSearchParams();
    const requestedCourseId = searchParams.get("courseId");

    const [courses, setCourses] = useState<Course[]>([]);
    const [coursesLoading, setCoursesLoading] = useState(true);
    const [coursesError, setCoursesError] = useState("");
    const [selectedCourseId, setSelectedCourseId] = useState(requestedCourseId ?? "");
    const [selectedType, setSelectedType] = useState<EnrollmentType | "">("");
    const [partnerEmail, setPartnerEmail] = useState("");
    const [partnerError, setPartnerError] = useState("");
    // Individualno i u paru: prijava ide kao poruka (kontakt forma), dok backend nema te tokove.
    const [showRequest, setShowRequest] = useState(false);
    const { user } = useAuth();

    useEffect(() => {
        let active = true;

        async function loadCourses() {
            try {
                const publishedCourses = await getCourses();
                if (active) {
                    setCourses(publishedCourses);
                    setSelectedCourseId((current) => {
                        if (current && publishedCourses.some((course) => course.id === current)) return current;
                        return publishedCourses[0]?.id ?? "";
                    });
                }
            } catch (error) {
                if (active) {
                    setCoursesError(error instanceof Error ? error.message : "Došlo je do greške pri učitavanju kurseva.");
                }
            } finally {
                if (active) setCoursesLoading(false);
            }
        }

        loadCourses();
        return () => { active = false; };
    }, []);

    const selectedCourse = useMemo(
        () => courses.find((course) => course.id === selectedCourseId),
        [courses, selectedCourseId]
    );

    function handleContinue() {
        if (selectedType === "pair" && !isValidEmail(partnerEmail.trim())) {
            setPartnerError("Unesi ispravnu e-mail adresu osobe sa kojom želiš da učiš.");
            document.getElementById("partner-email")?.focus();
            return;
        }

        setShowRequest(true);
    }

    function requestMessage() {
        const course = selectedCourse ? `„${selectedCourse.name}”` : "";
        const partner = partnerEmail.trim();

        if (selectedType === "pair") {
            return `Želim da se prijavim na kurs ${course}, nastava u paru${partner ? ` sa osobom: ${partner}` : ""}.\nTermini koji nam odgovaraju: `;
        }

        return `Želim da se prijavim na kurs ${course}, individualna nastava.\nTermini koji mi odgovaraju: `;
    }

    return (
        <main className="flex-1 bg-mist px-4 py-10 sm:px-6 sm:py-16">
            <div className="mx-auto max-w-5xl">
                <Link href="/courses" className="mb-7 inline-flex items-center gap-2 text-sm font-medium text-zinc-600 transition hover:text-zinc-900">
                    <ArrowLeftIcon /> Svi kursevi
                </Link>

                <div className="mb-10 max-w-2xl">
                    <h1 className="text-3xl font-bold tracking-tight text-zinc-900 sm:text-4xl">Prijava na kurs</h1>
                    <p className="mt-4 text-base leading-7 text-zinc-600">
                        Izaberi kurs i način na koji želiš da učiš španski. Svaki način pohađanja ima svoje korake.
                    </p>
                </div>

                <section className="rounded-3xl border border-purple-100 bg-white p-5 shadow-sm sm:p-8">
                    <div className="mb-7 flex items-start gap-4">
                        <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-purple-100 font-semibold text-purple-800">1</span>
                        <div>
                            <h2 className="text-xl font-semibold text-zinc-900">Izaberi kurs</h2>
                            <p className="mt-1 text-sm text-zinc-500">Prikazani su objavljeni kursevi iz kataloga.</p>
                        </div>
                    </div>

                    {coursesLoading ? (
                        <div className="rounded-2xl bg-zinc-50 p-5 text-sm text-zinc-500">Učitavanje kurseva…</div>
                    ) : coursesError ? (
                        <div className="rounded-2xl border border-red-200 bg-red-50 p-5 text-sm text-red-700">{coursesError}</div>
                    ) : courses.length === 0 ? (
                        <div className="rounded-2xl border border-dashed border-zinc-300 bg-zinc-50 p-6 text-sm text-zinc-600">
                            Trenutno nema objavljenih kurseva.
                        </div>
                    ) : (
                        <div className="grid gap-3 sm:grid-cols-2">
                            {courses.map((course) => {
                                const selected = selectedCourseId === course.id;
                                return (
                                    <button
                                        key={course.id}
                                        type="button"
                                        onClick={() => { setSelectedCourseId(course.id); setShowRequest(false); }}
                                        aria-pressed={selected}
                                        className={`flex items-center justify-between gap-4 rounded-2xl border p-4 text-left transition ${selected ? "border-purple-400 bg-purple-50 ring-2 ring-purple-100" : "border-zinc-200 bg-white hover:border-purple-200 hover:bg-purple-50/40"}`}
                                    >
                                        <span className="min-w-0">
                                            <span className="block font-semibold text-zinc-900">{course.name}</span>
                                            <span className="mt-1 block text-sm text-zinc-500">{coursePriceLabel(course.prices)}</span>
                                        </span>
                                        <span className={`flex h-6 w-6 shrink-0 items-center justify-center rounded-full border ${selected ? "border-purple-700 bg-purple-700 text-white" : "border-zinc-300 text-transparent"}`}><CheckIcon className="h-3.5 w-3.5" /></span>
                                    </button>
                                );
                            })}
                        </div>
                    )}
                </section>

                <section className="mt-6 rounded-3xl border border-purple-100 bg-white p-5 shadow-sm sm:p-8">
                    <div className="mb-7 flex items-start gap-4">
                        <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-purple-100 font-semibold text-purple-800">2</span>
                        <div>
                            <h2 className="text-xl font-semibold text-zinc-900">Izaberi način pohađanja</h2>
                            <p className="mt-1 text-sm text-zinc-500">Možeš da promeniš izbor pre potvrde prijave.</p>
                        </div>
                    </div>

                    <div className="grid gap-4 md:grid-cols-3">
                        {enrollmentOptions.map((option) => {
                            const selected = selectedType === option.id;
                            return (
                                <button
                                    key={option.id}
                                    type="button"
                                    onClick={() => { setSelectedType(option.id); setShowRequest(false); }}
                                    aria-pressed={selected}
                                    className={`rounded-2xl border p-5 text-left transition ${selected ? "border-purple-400 bg-purple-50 ring-2 ring-purple-100" : "border-zinc-200 bg-white hover:border-purple-300"}`}
                                >
                                    <span className="flex items-start justify-between gap-3">
                                        <span className="block text-lg font-semibold text-zinc-900">{option.title}</span>
                                        <span className={`mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full border ${selected ? "border-purple-700 bg-purple-700 text-white" : "border-zinc-300 text-transparent"}`}><CheckIcon className="h-3.5 w-3.5" /></span>
                                    </span>
                                    <span className="mt-1 block text-sm font-medium text-purple-700">{option.subtitle}</span>
                                    <span className="mt-3 block text-sm leading-6 text-zinc-500">{option.description}</span>
                                    {selectedCourse?.prices[option.id] != null && (
                                        <span className="mt-4 block text-base font-semibold text-zinc-900">
                                            {formatRsd(selectedCourse.prices[option.id] as number)}
                                            <span className="text-sm font-normal text-zinc-500"> po osobi</span>
                                        </span>
                                    )}
                                </button>
                            );
                        })}
                    </div>

                    {selectedType && (
                        <div className="mt-7 rounded-2xl bg-mist p-5 sm:p-6">
                            {selectedType === "individual" && (
                                <>
                                    <h3 className="text-lg font-semibold text-zinc-900">Individualna nastava</h3>
                                    <p className="mt-2 max-w-2xl text-sm leading-6 text-zinc-600">
                                        Časovi jedan na jedan, sa profesorom i terminom koji dogovaramo zajedno sa tobom. Klikni „Nastavi” i pošalji nam prijavu.
                                    </p>
                                </>
                            )}

                            {selectedType === "pair" && (
                                <>
                                    <h3 className="text-lg font-semibold text-zinc-900">Prijava u paru</h3>
                                    <p className="mt-2 max-w-2xl text-sm leading-6 text-zinc-600">
                                        Unesi e-mail adresu osobe sa kojom želiš da učiš, pa klikni „Nastavi”.
                                    </p>
                                    <label htmlFor="partner-email" className="mt-5 block text-sm font-medium text-zinc-700">E-mail prijatelja</label>
                                    <input
                                        id="partner-email"
                                        type="email"
                                        autoComplete="email"
                                        value={partnerEmail}
                                        onChange={(event) => { setPartnerEmail(event.target.value); setPartnerError(""); setShowRequest(false); }}
                                        placeholder="ime@email.com"
                                        aria-invalid={Boolean(partnerError)}
                                        aria-describedby="partner-email-error"
                                        className="mt-2 w-full max-w-md rounded-xl border border-zinc-300 bg-white px-4 py-3 text-sm text-zinc-900 outline-none transition placeholder:text-zinc-400 focus:border-purple-400 focus:ring-2 focus:ring-purple-100"
                                    />
                                    {partnerError && (
                                        <p id="partner-email-error" role="alert" className="mt-2 text-sm text-red-600">{partnerError}</p>
                                    )}
                                </>
                            )}

                            {selectedType === "group" && (
                                <>
                                    <h3 className="text-lg font-semibold text-zinc-900">Grupna nastava</h3>
                                    <p className="mt-2 max-w-2xl text-sm leading-6 text-zinc-600">
                                        Izaberi grupu čiji ti termini odgovaraju. Grupa počinje kad se skupi dovoljno polaznika.
                                    </p>
                                    {selectedCourse ? (
                                        <GroupPicker courseId={selectedCourse.id} courseName={selectedCourse.name} />
                                    ) : (
                                        <p className="mt-4 text-sm text-zinc-500">Prvo izaberi kurs.</p>
                                    )}
                                </>
                            )}
                        </div>
                    )}

                    {selectedType !== "group" && (
                    <div className="mt-8 flex flex-col gap-4 border-t border-zinc-100 pt-6 sm:flex-row sm:items-center sm:justify-between">
                        <p className="text-sm text-zinc-500">{selectedCourse ? `Izabrani kurs: ${selectedCourse.name}` : "Prvo izaberi kurs."}</p>
                        <button
                            type="button"
                            onClick={handleContinue}
                            disabled={!selectedCourse || !selectedType || coursesLoading || Boolean(coursesError)}
                            className="rounded-full bg-lavender px-7 py-3.5 text-sm font-semibold text-zinc-900 transition hover:bg-lavender-strong disabled:cursor-not-allowed disabled:opacity-50"
                        >
                            Nastavi
                        </button>
                    </div>
                    )}
                    {showRequest && selectedType !== "group" && (
                        <div className="mt-6 rounded-2xl bg-lavender p-5 sm:p-7">
                            <h3 className="text-lg font-semibold text-zinc-900">Pošalji prijavu</h3>
                            <p className="mb-5 mt-1 text-sm leading-6 text-zinc-700">
                                Dopuni termine koji ti odgovaraju i pošalji. Javljamo ti se mejlom da dogovorimo profesora i početak.
                            </p>
                            <ContactForm
                                key={`${selectedCourseId}-${selectedType}`}
                                defaultName={[user?.firstName, user?.lastName].filter(Boolean).join(" ")}
                                defaultEmail={user?.email}
                                defaultMessage={requestMessage()}
                                submitLabel="Pošalji prijavu"
                            />
                        </div>
                    )}
                </section>
            </div>
        </main>
    );
}

export default function EnrollmentPage() {
    return (
        <Suspense fallback={<main className="flex-1 bg-mist px-6 py-16 text-center text-zinc-500">Učitavanje…</main>}>
            <EnrollmentContent />
        </Suspense>
    );
}
