import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  /* config options here */
  // Docker atvaizdui: savarankiškas serveris (.next/standalone) be viso node_modules.
  output: "standalone",
  cacheComponents: true,
  partialPrefetching: true,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
