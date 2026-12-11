import { NextResponse } from "next/server";
import { listMeshyLog } from "../../../../lib/meshy-log";
import { getClientKey, rateLimit } from "../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

export async function GET(req: Request) {
  const limited = rateLimit(`meshy-log:${getClientKey(req)}`, 20);
  if (!limited.ok) {
    return NextResponse.json(
      { error: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429 },
    );
  }

  const url = new URL(req.url);
  const limit = Number(url.searchParams.get("limit") || "50");
  return NextResponse.json({
    ok: true,
    entries: listMeshyLog(Number.isFinite(limit) ? limit : 50),
    durablePath:
      "/cursor/stores/bc-076ca061-9bd3-41cd-819e-6f7004622d46/internal/meshy-credit-log.md",
  });
}
