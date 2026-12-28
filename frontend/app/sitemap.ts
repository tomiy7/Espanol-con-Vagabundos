import type { MetadataRoute } from "next";
import { getCourses } from "../src/lib/api/courses";
import { SITE_URL } from "../src/lib/siteUrl";

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
    const pages = ["", "/courses", "/enrollment", "/register", "/login", "/uslovi-koriscenja", "/politika-privatnosti"];

    // Kad Courses ne odgovori, sitemap i dalje vraca stalne strane.
    const courses = await getCourses().catch(() => []);

    return [
        ...pages.map((path) => ({ url: `${SITE_URL}${path}` })),
        ...courses.map((course) => ({ url: `${SITE_URL}/courses/${course.id}` })),
    ];
}
