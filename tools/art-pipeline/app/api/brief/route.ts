import { NextResponse } from "next/server";
import { generateBrief } from "../../../lib/gemini";
import {
  assertBodyBudget,
  assertImageBudget,
  getClientKey,
  rateLimit,
} from "../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Body = {
  slotId?: string;
  pieceType?: string;
  goal?: string;
  referenceNotes?: string;
  referenceImageBase64?: string;
  referenceMime?: string;
};

export async function POST(req: Request) {
  const limited = rateLimit(`brief:${getClientKey(req)}`, 12);
  if (!limited.ok) {
    return NextResponse.json(
      { error: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429 },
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
    if (body.referenceImageBase64) {
      const bytes = Math.floor((body.referenceImageBase64.length * 3) / 4);
      assertImageBudget(bytes);
    }
  } catch (err) {
    return NextResponse.json(
      { error: err instanceof Error ? err.message : "Budget exceeded" },
      { status: 413 },
    );
  }

  const mime = body.referenceMime || "image/png";
  if (body.referenceImageBase64 && !/^image\/(png|jpeg|jpg|webp)$/.test(mime)) {
    return NextResponse.json({ error: "Unsupported reference mime" }, { status: 400 });
  }

  const result = await generateBrief({
    slotId: body.slotId,
    pieceType: body.pieceType,
    goal: body.goal,
    referenceNotes: body.referenceNotes,
    referenceImageBase64: body.referenceImageBase64,
    referenceMime: body.referenceImageBase64 ? mime : undefined,
  });

  return NextResponse.json(result);
}
