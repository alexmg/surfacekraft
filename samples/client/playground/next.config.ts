import type { NextConfig } from "next";

/** A source `frame-ancestors` can take safely: an https origin, optionally with a `*.` subdomain wildcard and a port. */
const ORIGIN = /^https:\/\/(\*\.)?[a-z0-9-]+(\.[a-z0-9-]+)+(:\d+)?$/i;

/**
 * Origins allowed to embed the playground in an iframe. More origins go in
 * FRAME_ANCESTORS (space-separated, read at build time). Anything that is not a
 * plain https origin is dropped.
 */
const extraAncestors = (process.env.FRAME_ANCESTORS ?? "")
  .split(/\s+/)
  .filter(Boolean)
  .filter((source) => {
    if (ORIGIN.test(source)) return true;
    console.warn(`FRAME_ANCESTORS: ignoring "${source}", not an https origin`);
    return false;
  });
const FRAME_ANCESTORS = ["'self'", ...extraAncestors].join(" ");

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
    value: `frame-ancestors ${FRAME_ANCESTORS}`,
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
