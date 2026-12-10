import { NextResponse } from "next/server";
import { AUDIO_NOTE, FORMAT_GUIDE, PALETTE, PIECE_KEYS, UNITY_SLOTS } from "../../../lib/unity-slots";

export const runtime = "nodejs";

export async function GET() {
  return NextResponse.json({
    slots: UNITY_SLOTS,
    pieces: PIECE_KEYS,
    formats: FORMAT_GUIDE,
    palette: PALETTE,
    audio: AUDIO_NOTE,
  });
}
