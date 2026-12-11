import { NextResponse } from "next/server";
import { getMeshyDownload } from "../../../../../../lib/meshy";
import { getClientKey, rateLimit } from "../../../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Ctx = { params: Promise<{ id: string }> };

export async function GET(req: Request, ctx: Ctx) {
  const limited = rateLimit(`meshy-download:${getClientKey(req)}`, 12);
  if (!limited.ok) {
    return NextResponse.json(
      { error: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429, headers: { "Retry-After": String(limited.retryAfterSec) } },
    );
  }

  const { id } = await ctx.params;
  const result = await getMeshyDownload(id);
  if (!result.ok) {
    return NextResponse.json({ error: result.error }, { status: result.status });
  }

  return NextResponse.json({ ok: true, download: result.download });
}
