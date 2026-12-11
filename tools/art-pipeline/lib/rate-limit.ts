/** Simple in-memory sliding window. Resets per process; enough for private-app safeguards. */

type Bucket = { timestamps: number[] };

const buckets = new Map<string, Bucket>();

const WINDOW_MS = 60_000;
const MAX_PER_WINDOW = 20;
const MAX_BODY_CHARS = 120_000;
const MAX_IMAGE_BYTES = 4 * 1024 * 1024;

export function getClientKey(req: Request): string {
  const fwd = req.headers.get("x-forwarded-for");
  if (fwd) return fwd.split(",")[0]?.trim() || "anon";
  return req.headers.get("x-real-ip") || "anon";
}

export function rateLimit(key: string, max = MAX_PER_WINDOW): { ok: true } | { ok: false; retryAfterSec: number } {
  const now = Date.now();
  const bucket = buckets.get(key) ?? { timestamps: [] };
  bucket.timestamps = bucket.timestamps.filter((t) => now - t < WINDOW_MS);
  if (bucket.timestamps.length >= max) {
    const oldest = bucket.timestamps[0] ?? now;
    buckets.set(key, bucket);
    return { ok: false, retryAfterSec: Math.ceil((WINDOW_MS - (now - oldest)) / 1000) };
  }
  bucket.timestamps.push(now);
  buckets.set(key, bucket);
  return { ok: true };
}

export function assertBodyBudget(text: string): void {
  if (text.length > MAX_BODY_CHARS) {
    throw new Error(`Request too large (max ${MAX_BODY_CHARS} chars)`);
  }
}

export function assertImageBudget(byteLength: number): void {
  if (byteLength > MAX_IMAGE_BYTES) {
    throw new Error(`Image too large (max ${MAX_IMAGE_BYTES} bytes)`);
  }
}

/** Meshy create is credit-metered — keep concurrency low (rulebook §2). */
export const MESHY_CREATE_MAX_PER_WINDOW = 2;
export const MESHY_POLL_MAX_PER_WINDOW = 30;
export const MESHY_MAX_IMAGE_BYTES = 20 * 1024 * 1024;

export const LIMITS = {
  windowMs: WINDOW_MS,
  maxPerWindow: MAX_PER_WINDOW,
  maxBodyChars: MAX_BODY_CHARS,
  maxImageBytes: MAX_IMAGE_BYTES,
  meshyCreateMaxPerWindow: MESHY_CREATE_MAX_PER_WINDOW,
  meshyPollMaxPerWindow: MESHY_POLL_MAX_PER_WINDOW,
  meshyMaxImageBytes: MESHY_MAX_IMAGE_BYTES,
} as const;
