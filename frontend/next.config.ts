import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Za Docker: build pravi .next/standalone sa server.js i samo potrebnim paketima.
  output: "standalone",
};

export default nextConfig;
