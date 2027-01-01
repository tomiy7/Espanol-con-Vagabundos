"use client";

// Da li trenutni korisnik sme da vidi lekcije kursa (Groups: GET /enrollments/access).
// Osoblje (profesor/admin) vidi sve. Ovo je za PRIKAZ (katanci); sadrzaj stiti CoursesService
// (GET /courses/lessons/{id} proverava upis i otkljucane lekcije).

import { useAuth } from "../../hooks/useAuth";
import { useAsync } from "../../hooks/useAsync";
import { getCourseAccess, getMyEnrollments, type MyEnrollment } from "../../lib/api/groups";

export type CourseAccessState =
    | { kind: "loading" }
    | { kind: "guest" }
    | { kind: "staff" }
    | { kind: "active"; unlockedLessons: number; accessUntil: string | null; frozen: boolean }
    /** Prijavljen, bez pristupa; enrollment je njegova prijava na ovaj kurs ako postoji. */
    | { kind: "none"; enrollment: MyEnrollment | null }
    | { kind: "error" };

async function loadAccess(courseId: string) {
    const [access, mine] = await Promise.all([getCourseAccess(courseId), getMyEnrollments()]);
    const enrollment =
        mine.find((e) => e.courseId === courseId && e.status !== "Cancelled" && e.status !== "Completed") ?? null;

    return { access, enrollment };
}

export function useCourseAccess(courseId: string) {
    const { user, isAuthenticated, loading: authLoading } = useAuth();
    const isStaff = user?.role === "admin" || user?.role === "professor";
    const shouldLoad = isAuthenticated && !isStaff;

    const result = useAsync(
        () => (shouldLoad ? loadAccess(courseId) : Promise.resolve(null)),
        `${courseId}:${shouldLoad ? user?.id : "-"}`
    );

    let state: CourseAccessState;

    if (authLoading) state = { kind: "loading" };
    else if (!isAuthenticated) state = { kind: "guest" };
    else if (isStaff) state = { kind: "staff" };
    else if (result.loading) state = { kind: "loading" };
    else if (result.error !== undefined || !result.data) state = { kind: "error" };
    else if (result.data.access.hasAccess) {
        const { unlockedLessons, accessUntil, status } = result.data.access;
        state = { kind: "active", unlockedLessons, accessUntil: accessUntil ?? null, frozen: status === "Frozen" };
    }
    else state = { kind: "none", enrollment: result.data.enrollment };

    /** index: 0 za prvu lekciju po redu. */
    function isLocked(index: number) {
        if (state.kind === "staff" || state.kind === "loading" || state.kind === "error") return false;
        if (state.kind === "active") return index >= state.unlockedLessons;
        return true;
    }

    // Spisak lekcija vide samo upisani polaznici i osoblje; ostali vide samo poruku za prijavu.
    const canSeeLessons = state.kind === "active" || state.kind === "staff";

    return { state, isLocked, canSeeLessons };
}
