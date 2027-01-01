import type { MetadataRoute } from "next";
import { SITE_URL } from "../src/lib/siteUrl";

export default function robots(): MetadataRoute.Robots {
    return {
        rules: {
            userAgent: "*",
            allow: "/",
            // Nalozi, paneli i linkovi iz mejlova nemaju sta da traze u pretrazi.
            disallow: ["/admin", "/professor", "/my-account", "/api/", "/verify-email", "/reset-password", "/invitations"],
        },
        sitemap: `${SITE_URL}/sitemap.xml`,
    };
}
