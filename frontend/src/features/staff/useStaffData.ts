"use client";

// Imena za panele umesto ID-jeva: profesori (Auth) i kursevi (Courses).
// Dostupno i profesoru; spisak svih korisnika cita samo admin.

import { useAsync } from "../../hooks/useAsync";
import { getProfessors, type Professor } from "../../lib/api/auth";
import { getCourseOptions, type CourseOption } from "../../lib/api/courses";

export type StaffData = {
    professors: Professor[];
    courses: CourseOption[];
    professorName: (id: string | null) => string;
    courseName: (id: string | null) => string;
};

async function loadStaffData(): Promise<StaffData> {
    const [professors, courses] = await Promise.all([getProfessors(), getCourseOptions()]);

    return {
        professors,
        courses,
        professorName: (id) => professors.find((p) => p.id === id)?.fullName ?? "Nepoznat profesor",
        courseName: (id) => courses.find((c) => c.id === id)?.name ?? "Nepoznat kurs",
    };
}

export function useStaffData() {
    return useAsync(loadStaffData);
}
