/**
 * In-process Meshy credit call log (rulebook §8).
 * Agents should also append durable entries under store internal/meshy-credit-log.md.
 */

export type MeshyLogEntry = {
  id: string;
  at: string;
  slot: string;
  mode: "live" | "mock";
  inputMode: "image-to-3D" | "text-to-3D";
  taskId: string;
  promptHash: string;
  isFreeRetry: boolean;
  creditsUsed: number | null;
  outcome: string;
  status?: string;
  note?: string;
};

const MAX_ENTRIES = 200;
const entries: MeshyLogEntry[] = [];

export function appendMeshyLog(entry: Omit<MeshyLogEntry, "id" | "at"> & { id?: string; at?: string }): MeshyLogEntry {
  const full: MeshyLogEntry = {
    id: entry.id || `log_${Date.now()}_${Math.random().toString(36).slice(2, 8)}`,
    at: entry.at || new Date().toISOString(),
    slot: entry.slot,
    mode: entry.mode,
    inputMode: entry.inputMode,
    taskId: entry.taskId,
    promptHash: entry.promptHash,
    isFreeRetry: entry.isFreeRetry,
    creditsUsed: entry.creditsUsed,
    outcome: entry.outcome,
    status: entry.status,
    note: entry.note,
  };
  entries.unshift(full);
  if (entries.length > MAX_ENTRIES) entries.length = MAX_ENTRIES;
  return full;
}

export function listMeshyLog(limit = 50): MeshyLogEntry[] {
  return entries.slice(0, Math.max(1, Math.min(limit, MAX_ENTRIES)));
}

export function updateMeshyLogByTask(
  taskId: string,
  patch: Partial<Pick<MeshyLogEntry, "creditsUsed" | "outcome" | "status" | "note">>,
): MeshyLogEntry | null {
  const idx = entries.findIndex((e) => e.taskId === taskId);
  if (idx < 0) return null;
  entries[idx] = { ...entries[idx]!, ...patch };
  return entries[idx]!;
}

/** Stable short hash of pristine prompt for retry family identity. */
export async function hashPrompt(text: string): Promise<string> {
  const data = new TextEncoder().encode(text);
  const digest = await crypto.subtle.digest("SHA-256", data);
  const bytes = Array.from(new Uint8Array(digest));
  return bytes
    .slice(0, 8)
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}
