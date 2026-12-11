import { NextResponse } from "next/server";
import { getMeshyTask } from "../../../../../lib/meshy";
import { getClientKey, rateLimit, MESHY_POLL_MAX_PER_WINDOW } from "../../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Ctx = { params: Promise<{ id: string }> };

export async function GET(req: Request, ctx: Ctx) {
  const limited = rateLimit(`meshy-poll:${getClientKey(req)}`, MESHY_POLL_MAX_PER_WINDOW);
  if (!limited.ok) {
    return NextResponse.json(
      { error: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429, headers: { "Retry-After": String(limited.retryAfterSec) } },
    );
  }

  const { id } = await ctx.params;
  const result = await getMeshyTask(id);
  if (!result.ok) {
    return NextResponse.json({ error: result.error }, { status: result.status });
  }

  const headers: Record<string, string> = {};
  const retry = result.task.meta?.retryAfterSec;
  if (retry) headers["Retry-After"] = String(retry);

  return NextResponse.json({ ok: true, task: result.task }, { headers });
}
