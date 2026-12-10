import { NextResponse } from "next/server";
import { smokeTestGemini, keyPresence } from "../../../lib/gemini";
import { getClientKey, rateLimit, LIMITS } from "../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

export async function GET(req: Request) {
  const limited = rateLimit(`smoke:${getClientKey(req)}`, 10);
  if (!limited.ok) {
    return NextResponse.json(
      { ok: false, message: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429, headers: { "Retry-After": String(limited.retryAfterSec) } },
    );
  }

  const result = await smokeTestGemini();
  const presence = keyPresence();

  return NextResponse.json({
    ok: result.ok,
    mode: result.mode,
    model: result.model,
    message: result.message,
    latencyMs: result.latencyMs,
    keyConfigured: result.keyConfigured,
    keyHint: presence.keyHint,
    limits: LIMITS,
  });
}
