import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Za Docker: build pravi .next/standalone sa server.js i samo potrebnim paketima.
  output: "standalone",

  // Directus Live Preview prikazuje sajt u iframe-u; dozvoljeno samo sajtu i Directusu.
  async headers() {
    const directusUrl = process.env.NEXT_PUBLIC_DIRECTUS_URL ?? "";

    return [
      {
        source: "/:path*",
        headers: [
          {
            key: "Content-Security-Policy",
            value: `frame-ancestors 'self' ${directusUrl}`.trim(),
          },
        ],
      },
    ];
  },
};

export default nextConfig;
