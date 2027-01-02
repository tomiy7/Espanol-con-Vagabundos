import { apiRequest } from "./http";

export type CourseProgress = {
    courseId: string;
    completedSectionIds: string[];
    percentage: number;
    /** Sve je oznaceno i prosla je poslednja nedelja kursa. */
    completedAt: string | null;
};

/** Napredak se vodi po upisu; osoblje dobija prazan. */
export function getCourseProgress(courseId: string) {
    return apiRequest<CourseProgress>("courses", `/progress/courses/${encodeURIComponent(courseId)}`, {
        auth: true,
        isValid: (data) => Array.isArray((data as CourseProgress | null)?.completedSectionIds),
    });
}

/** Ponovljen poziv je bezopasan (204). */
export function setSectionCompleted(sectionId: string, completed: boolean) {
    return apiRequest<null>("courses", `/progress/sections/${encodeURIComponent(sectionId)}/complete`, {
        method: completed ? "POST" : "DELETE",
        auth: true,
    });
}
