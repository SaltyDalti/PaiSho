import { NextResponse } from "next/server";
import { smokeTestMeshy, meshyKeyPresence } from "../../../../lib/meshy";
import { getClientKey, rateLimit, LIMITS } from "../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

export async function GET(req: Request) {
  const limited = rateLimit(`meshy-smoke:${getClientKey(req)}`, 10);
  if (!limited.ok) {
    return NextResponse.json(
      { ok: false, message: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429, headers: { "Retry-After": String(limited.retryAfterSec) } },
    );
  }

  const result = await smokeTestMeshy();
  const presence = meshyKeyPresence();

  return NextResponse.json({
    ok: result.ok,
    mode: result.mode,
    message: result.message,
    latencyMs: result.latencyMs,
    keyConfigured: result.keyConfigured,
    keyHint: presence.keyHint,
    balance: result.balance,
    creditNote: result.creditNote,
    limits: {
      createMaxPerWindow: LIMITS.meshyCreateMaxPerWindow,
      pollMaxPerWindow: LIMITS.meshyPollMaxPerWindow,
      windowMs: LIMITS.windowMs,
      maxImageBytes: LIMITS.meshyMaxImageBytes,
    },
  });
}
