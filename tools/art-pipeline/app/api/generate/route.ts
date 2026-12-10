import { NextResponse } from "next/server";
import { generateOrMockImage } from "../../../lib/gemini";
import {
  assertBodyBudget,
  assertImageBudget,
  getClientKey,
  rateLimit,
} from "../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Body = {
  prompt?: string;
  slotId?: string;
  style?: "albedo" | "sprite" | "board" | "ui";
  referenceImageBase64?: string;
  referenceMime?: string;
};

export async function POST(req: Request) {
  const limited = rateLimit(`generate:${getClientKey(req)}`, 8);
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

  const prompt = (body.prompt || "").trim();
  if (!prompt || prompt.length > 4000) {
    return NextResponse.json({ error: "prompt required (max 4000 chars)" }, { status: 400 });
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

  const result = await generateOrMockImage({
    prompt,
    slotId: body.slotId,
    style: body.style,
    referenceImageBase64: body.referenceImageBase64,
    referenceMime: body.referenceImageBase64 ? mime : undefined,
  });

  return NextResponse.json(result);
}
