/** @type {import('next').NextConfig} */
const nextConfig = {
  reactStrictMode: true,
  poweredByHeader: false,
  // Serialize page-data workers. Parallel Collecting page data against a shared
  // or half-written .next has produced bare "Unexpected end of JSON input" at JSON.parse.
  experimental: {
    cpus: 1,
  },
};

export default nextConfig;
