import type { NextConfig } from "next";

/**
 * Sent with every response. The CSP only limits framing: a full policy would
 * break MapLibre (workers, blob URLs) and the inline styles the renderers set.
 * There is no X-Frame-Options, which cannot name the sites allowed to frame.
 */
const SECURITY_HEADERS = [
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
  {
    key: "Content-Security-Policy",
    value: "frame-ancestors 'self'",
  },
  {
    key: "Permissions-Policy",
    value: "camera=(), microphone=(), geolocation=()",
  },
  {
    key: "Strict-Transport-Security",
    value: "max-age=63072000; includeSubDomains",
  },
];

const isStaticExport = process.env.NEXT_OUTPUT === "export";

const nextConfig: NextConfig = {
  devIndicators: false,
  poweredByHeader: false,
  experimental: {
    agentUpgrade: "security",
  },
  ...(isStaticExport
    ? {
        output: "export",
        images: { unoptimized: true },
      }
    : {
        async headers() {
          return [{ source: "/:path*", headers: SECURITY_HEADERS }];
        },
        // "Watch a build" lived at /build; the folder is named `watch` because monorepos often ignore `build/` directories.
        async redirects() {
          return [{ source: "/build", destination: "/watch", permanent: true }];
        },
      }),
};

export default nextConfig;
