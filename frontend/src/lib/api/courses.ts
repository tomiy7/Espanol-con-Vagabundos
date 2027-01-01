import { ApiError, apiRequest, hasArrays } from "./http";

// Kursevi i lekcije se citaju iz CoursesService-a, ne direktno iz Directus-a:
// Courses ne vraca ID PDF-a e-knjige, a lekcije daje samo upisanim ucenicima
// (otkljucane lekcije) i osoblju. Directus ostaje samo za slike (/assets).

/** Cene po osobi u RSD; null = jos nije uneta u Directus-u. */
export type CoursePrices = {
    individual: number | null;
    pair: number | null;
    group: number | null;
    ebook: number | null;
};

export type CourseListItem = {
    id: string;
    name: string;
    slug: string;
    description: string | null;
    prices: CoursePrices;
    thumbnail: string | null;
    level: string | null;
    durationWeeks: number | null;
};

export type CourseLessonItem = {
    id: string;
    title: string;
    order: number;
    recordingUrlDate: string | null;
    /** Samo ID-jevi (bez sadrzaja), za procenat napretka. */
    sectionIds: string[];
};

export type CourseDetail = CourseListItem & {
    lessons: CourseLessonItem[];
};

export type LessonSection = {
    id: string;
    title: string;
    /** Editor.js JSON ({ blocks: [...] }); string ako u bazi nije validan JSON. */
    content: unknown;
    order: number;
};

export type LessonDetail = {
    id: string;
    courseId: string;
    title: string;
    order: number;
    recordingUrl: string | null;
    sections: LessonSection[];
    /** Zadaci za vezbu (bez tacnog odgovora; predaja jos ne postoji). */
    tasks?: LessonTask[];
};

export type LessonTask = {
    id: string;
    type: string;
    question: string;
    points: number;
    order: number;
};

/** Greske GET /courses/lessons/{id} (vidi docs/FRONTEND-INTEGRATION.md 5). */
export const LESSON_ERROR = {
    noAccess: "NO_COURSE_ACCESS",
    locked: "LESSON_LOCKED",
    notFound: "LESSON_NOT_FOUND",
    unavailable: "ACCESS_CHECK_UNAVAILABLE",
} as const;

/** Objavljeni kursevi (javno). */
export async function getCourses() {
    const courses = await apiRequest<CourseListItem[]>("courses", "/courses", {
        cache: "no-store",
        isValid: Array.isArray,
    });

    return [...courses].sort((a, b) => a.name.localeCompare(b.name, "sr"));
}

/** Objavljen kurs sa listom lekcija (javno). null = ne postoji ili nije objavljen.
 *  Sa previewSecret (pregled iz Directusa) i neobjavljen kurs i lekcije. */
export async function getCourse(courseId: string, previewSecret?: string) {
    try {
        return await apiRequest<CourseDetail>("courses", `/courses/${courseId}`, {
            cache: "no-store",
            headers: previewSecret ? { "X-Preview-Secret": previewSecret } : {},
            isValid: (data) => hasArrays(data, "lessons"),
        });
    } catch (error) {
        if (error instanceof ApiError && (error.status === 404 || error.status === 400)) {
            return null;
        }

        throw error;
    }
}

/** Sadrzaj lekcije: osoblje uvek, ucenik samo otkljucane lekcije svog kursa. */
export function getLesson(lessonId: string) {
    return apiRequest<LessonDetail>("courses", `/courses/lessons/${lessonId}`, {
        auth: true,
        isValid: (data) => hasArrays(data, "sections"),
    });
}

export type CourseOption = {
    id: string;
    name: string;
};

/** Nazivi objavljenih kurseva (za liste i padajuce menije u panelima). */
export async function getCourseOptions(): Promise<CourseOption[]> {
    const courses = await getCourses();

    return courses.map(({ id, name }) => ({ id, name }));
}

// --- Prikaz cena ---

const rsd = new Intl.NumberFormat("sr-RS", { maximumFractionDigits: 0 });

export function formatRsd(amount: number) {
    return `${rsd.format(amount)} RSD`;
}

/** Najniza cena kursa po osobi (grupa je obicno najjeftinija); null ako nijedna nije uneta. */
export function lowestCoursePrice(prices: CoursePrices | null | undefined) {
    const values = [prices?.group, prices?.pair, prices?.individual].filter(
        (value): value is number => typeof value === "number"
    );

    return values.length > 0 ? Math.min(...values) : null;
}

/** "od 8.000 RSD" ili "Cena uskoro", za kartice kurseva. */
export function coursePriceLabel(prices: CoursePrices | null | undefined) {
    const lowest = lowestCoursePrice(prices);

    return lowest === null ? "Cena uskoro" : `od ${formatRsd(lowest)}`;
}

/** Opis kursa je Editor.js JSON sacuvan kao tekst; ako nije JSON, prikazuje se kao paragraf. */
export function parseRichText(raw: unknown): { blocks?: { type: string; data: Record<string, unknown> }[] } | null {
    if (!raw) {
        return null;
    }

    if (typeof raw === "object") {
        return raw as { blocks?: { type: string; data: Record<string, unknown> }[] };
    }

    if (typeof raw === "string") {
        try {
            const parsed: unknown = JSON.parse(raw);

            if (parsed && typeof parsed === "object") {
                return parsed as { blocks?: { type: string; data: Record<string, unknown> }[] };
            }
        } catch {
            // obican tekst
        }

        return { blocks: [{ type: "paragraph", data: { text: raw } }] };
    }

    return null;
}

/** PDF: placena e-knjiga, bar jedna placena rata kursa, ili osoblje. */
export function downloadEbook(courseId: string) {
    return apiRequest<Blob>("courses", `/courses/${encodeURIComponent(courseId)}/ebook`, { auth: true, blob: true });
}
