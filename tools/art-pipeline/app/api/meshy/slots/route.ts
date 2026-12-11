import { NextResponse } from "next/server";
import { defaultsForSlot, emptyGate, GATE_KEYS, GATE_LABELS, meshyEligibleSlots } from "../../../../lib/meshy-gate";
import { PALETTE } from "../../../../lib/unity-slots";
import { getClientKey, rateLimit } from "../../../../lib/rate-limit";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

export async function GET(req: Request) {
  const limited = rateLimit(`meshy-slots:${getClientKey(req)}`, 30);
  if (!limited.ok) {
    return NextResponse.json(
      { error: "Rate limited", retryAfterSec: limited.retryAfterSec },
      { status: 429 },
    );
  }

  const slots = meshyEligibleSlots();
  return NextResponse.json({
    slots,
    gateKeys: GATE_KEYS,
    gateLabels: GATE_LABELS,
    emptyGate: emptyGate(),
    defaultBriefBySlotId: Object.fromEntries(slots.map((s) => [s.id, defaultsForSlot(s.id)])),
    preferredHeroSlotId: slots.find((s) => s.id === "piece-Tile_Jasmine")?.id || slots[0]?.id,
    palette: {
      whiteCeramic: PALETTE.whiteCeramic,
      redTerracotta: PALETTE.redTerracotta,
    },
    creditQueueNote:
      "Serial or tiny batches (1–2). One hero tile first. Image→3D preferred. Pristine locked prompts only — no Meshy ideation.",
  });
}
