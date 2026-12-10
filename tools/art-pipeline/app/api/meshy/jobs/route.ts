import { NextResponse } from "next/server";
import { createMeshyJob } from "../../../../lib/meshy";
import type { GateChecklist, LockedBrief } from "../../../../lib/meshy-gate";
import {
  assertBodyBudget,
  getClientKey,
  rateLimit,
  MESHY_CREATE_MAX_PER_WINDOW,
  MESHY_MAX_IMAGE_BYTES,
} from "../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Body = {
  slotId?: string;
  gate?: Partial<GateChecklist>;
  brief?: Partial<LockedBrief>;
  imageBase64?: string;
  imageMime?: string;
  isFreeRetry?: boolean;
};

export async function POST(req: Request) {
  const limited = rateLimit(`meshy-create:${getClientKey(req)}`, MESHY_CREATE_MAX_PER_WINDOW);
  if (!limited.ok) {
    return NextResponse.json(
      {
        error: "Rate limited — Meshy create capped for credit discipline (prefer serial / 1–2 jobs)",
        retryAfterSec: limited.retryAfterSec,
      },
      { status: 429, headers: { "Retry-After": String(limited.retryAfterSec) } },
    );
  }

  let body: Body;
  try {
    body = (await req.json()) as Body;
  } catch {
    return NextResponse.json({ error: "Invalid JSON" }, { status: 400 });
  }

  try {
    assertBodyBudget(JSON.stringify(body));
  } catch (err) {
    return NextResponse.json(
      { error: err instanceof Error ? err.message : "Budget exceeded" },
      { status: 413 },
    );
  }

  if (body.imageBase64) {
    const bytes = Math.floor((body.imageBase64.length * 3) / 4);
    if (bytes > MESHY_MAX_IMAGE_BYTES) {
      return NextResponse.json(
        { error: `Image too large (max ${MESHY_MAX_IMAGE_BYTES} bytes)` },
        { status: 413 },
      );
    }
  }

  const mime = body.imageMime || "image/png";
  if (body.imageBase64 && !/^image\/(png|jpeg|jpg|webp)$/.test(mime)) {
    return NextResponse.json({ error: "Unsupported image mime (png/jpeg/webp)" }, { status: 400 });
  }

  const result = await createMeshyJob({
    slotId: body.slotId || "",
    gate: body.gate || {},
    brief: body.brief || {},
    imageBase64: body.imageBase64,
    imageMime: body.imageBase64 ? mime : undefined,
    isFreeRetry: body.isFreeRetry,
  });

  if (!result.ok) {
    return NextResponse.json(
      {
        error: result.error,
        missing: result.missing,
        errors: result.errors,
      },
      { status: result.status },
    );
  }

  return NextResponse.json(
    {
      ok: true,
      task: result.task,
      logId: result.logId,
      creditQueueNote:
        "Low concurrency: prefer one hero tile (e.g. Tile_Jasmine) before batching. Use free retries on the same locked prompt before paid re-runs. No ideation mid-retry.",
    },
    { status: 202 },
  );
}
