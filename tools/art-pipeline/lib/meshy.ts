/**
 * Server-only Meshy API v2 helper.
 * Reads process.env.MESHY_API_KEY — never NEXT_PUBLIC_ / VITE_.
 * Mock/fallback when unset (local VM has no secret value).
 */

import {
  compactPromptForMeshyApi,
  formatPristinePrompt,
  type LockedBrief,
  type MeshyJobRequest,
  validateMeshyJob,
} from "./meshy-gate";
import { appendMeshyLog, hashPrompt, updateMeshyLogByTask } from "./meshy-log";

const MESHY_BASE = "https://api.meshy.ai/openapi/v2";
const DEFAULT_TEXTURE_MODEL = process.env.MESHY_TEXTURE_MODEL || "meshy-7";
const DEFAULT_AI_MODEL = process.env.MESHY_AI_MODEL || "latest";

export type MeshyMode = "live" | "mock";

export function getMeshyApiKey(): string | undefined {
  const key = process.env.MESHY_API_KEY?.trim();
  return key || undefined;
}

export function getMeshyMode(): MeshyMode {
  return getMeshyApiKey() ? "live" : "mock";
}

/** Never log or return the key. */
export function meshyKeyPresence(): { configured: boolean; mode: MeshyMode; keyHint: string } {
  const key = getMeshyApiKey();
  if (!key) {
    return { configured: false, mode: "mock", keyHint: "unset" };
  }
  return {
    configured: true,
    mode: "live",
    keyHint: `set (${key.length} chars)`,
  };
}

function redact(text: string): string {
  return text.replace(/[A-Za-z0-9_-]{20,}/g, "[redacted]").slice(0, 320);
}

function authHeaders(): HeadersInit {
  const key = getMeshyApiKey();
  if (!key) throw new Error("MESHY_API_KEY unset");
  return {
    Authorization: `Bearer ${key}`,
    "Content-Type": "application/json",
  };
}

export type MeshyBalance = {
  balance: number;
  monthly_credits: number;
  permanent_credits: number;
  monthly_resets_at: number | null;
};

export type SmokeResult = {
  ok: boolean;
  mode: MeshyMode;
  message: string;
  latencyMs: number;
  keyConfigured: boolean;
  balance: MeshyBalance | null;
  creditNote: string;
};

export async function smokeTestMeshy(): Promise<SmokeResult> {
  const started = Date.now();
  const presence = meshyKeyPresence();
  const creditNote =
    "Budget discipline: ~3000 credits/mo, 12 free retries/family, image→3D preferred, pristine prompts only, no ideation burns.";

  if (!presence.configured) {
    return {
      ok: true,
      mode: "mock",
      message:
        "MESHY_API_KEY unset on this runtime — mock smoke passed. Publish with personal secret bound for live calls.",
      latencyMs: Date.now() - started,
      keyConfigured: false,
      balance: {
        balance: 3000,
        monthly_credits: 3000,
        permanent_credits: 0,
        monthly_resets_at: null,
      },
      creditNote,
    };
  }

  try {
    const res = await fetch(`${MESHY_BASE}/balance`, {
      method: "GET",
      headers: authHeaders(),
      cache: "no-store",
    });
    if (!res.ok) {
      const errText = await res.text();
      return {
        ok: false,
        mode: "live",
        message: `Meshy balance HTTP ${res.status}: ${redact(errText)}`,
        latencyMs: Date.now() - started,
        keyConfigured: true,
        balance: null,
        creditNote,
      };
    }
    const balance = (await res.json()) as MeshyBalance;
    return {
      ok: true,
      mode: "live",
      message: `Meshy balance ok · ${balance.balance} credits spendable.`,
      latencyMs: Date.now() - started,
      keyConfigured: true,
      balance,
      creditNote,
    };
  } catch (err) {
    const msg = err instanceof Error ? err.message : "unknown error";
    return {
      ok: false,
      mode: "live",
      message: `Network/error calling Meshy: ${msg.replace(/key[=:]\S+/gi, "key=[redacted]")}`,
      latencyMs: Date.now() - started,
      keyConfigured: true,
      balance: null,
      creditNote,
    };
  }
}

export type MeshyTaskStatus = "PENDING" | "IN_PROGRESS" | "SUCCEEDED" | "FAILED" | "CANCELED";

export type MeshyTaskView = {
  id: string;
  type: string;
  status: MeshyTaskStatus | string;
  progress: number;
  created_at?: number;
  started_at?: number | null;
  finished_at?: number | null;
  expires_at?: number | null;
  preceding_tasks?: number;
  consumed_credits?: number | null;
  task_error?: { message?: string } | null;
  output?: {
    model_urls?: { glb?: string; [k: string]: string | undefined };
    thumbnail_url?: string | null;
  } | null;
  /** App metadata (mock + live echo). */
  meta?: {
    mode: MeshyMode;
    slot: string;
    assetSlot: string;
    inputMode: "image-to-3D" | "text-to-3D";
    promptHash: string;
    pristinePrompt: string;
    isFreeRetry: boolean;
    retryAfterSec?: number;
  };
};

type MockStore = {
  task: MeshyTaskView;
  createdAt: number;
  succeedAt: number;
};

const mockTasks = new Map<string, MockStore>();
const liveMeta = new Map<
  string,
  {
    slot: string;
    assetSlot: string;
    inputMode: "image-to-3D" | "text-to-3D";
    promptHash: string;
    pristinePrompt: string;
    isFreeRetry: boolean;
  }
>();

function toDataUri(base64: string, mime: string): string {
  return `data:${mime};base64,${base64}`;
}

export type CreateJobResult =
  | { ok: true; task: MeshyTaskView; logId: string }
  | { ok: false; status: number; missing?: string[]; errors?: string[]; error: string };

export async function createMeshyJob(req: MeshyJobRequest): Promise<CreateJobResult> {
  const validated = validateMeshyJob(req);
  if (!validated.ok) {
    return {
      ok: false,
      status: 400,
      missing: validated.missing,
      errors: validated.errors,
      error: "Gate or locked brief incomplete — refuse Meshy burn",
    };
  }

  const { brief, assetSlot, slotId } = validated;
  const pristine = formatPristinePrompt(brief);
  const promptHash = await hashPrompt(pristine);
  const compact = compactPromptForMeshyApi(brief);
  const isFreeRetry = Boolean(req.isFreeRetry);
  const mode = getMeshyMode();

  if (mode === "mock") {
    const id = `mock_meshy_${Date.now().toString(36)}`;
    const now = Date.now();
    const task: MeshyTaskView = {
      id,
      type: brief.inputMode === "image-to-3D" ? "image-to-3d" : "text-to-3d",
      status: "PENDING",
      progress: 0,
      created_at: now,
      preceding_tasks: 0,
      consumed_credits: 0,
      task_error: null,
      output: null,
      meta: {
        mode: "mock",
        slot: slotId,
        assetSlot,
        inputMode: brief.inputMode,
        promptHash,
        pristinePrompt: pristine,
        isFreeRetry,
        retryAfterSec: 2,
      },
    };
    mockTasks.set(id, { task, createdAt: now, succeedAt: now + 2500 });
    const log = appendMeshyLog({
      slot: assetSlot,
      mode: "mock",
      inputMode: brief.inputMode,
      taskId: id,
      promptHash,
      isFreeRetry,
      creditsUsed: 0,
      outcome: "created",
      status: "PENDING",
      note: "Mock job — no credits burned",
    });
    return { ok: true, task, logId: log.id };
  }

  try {
    const body =
      brief.inputMode === "image-to-3D"
        ? {
            image_url: toDataUri(req.imageBase64!, req.imageMime || "image/png"),
            ai_model: DEFAULT_AI_MODEL,
            texture_model: DEFAULT_TEXTURE_MODEL,
            texture_prompt: compact,
            target_formats: ["glb"],
            should_remesh: true,
            topology: "triangle",
            target_polycount: 12000,
          }
        : {
            prompt: compact,
            ai_model: DEFAULT_AI_MODEL,
            should_texture: true,
            texture_model: DEFAULT_TEXTURE_MODEL,
            target_formats: ["glb"],
            topology: "triangle",
            target_polycount: 12000,
          };

    const path = brief.inputMode === "image-to-3D" ? "image-to-3d" : "text-to-3d";
    const res = await fetch(`${MESHY_BASE}/${path}`, {
      method: "POST",
      headers: authHeaders(),
      body: JSON.stringify(body),
    });

    const retryAfterHeader = res.headers.get("Retry-After");
    const retryAfterSec = retryAfterHeader ? Number(retryAfterHeader) || 5 : 5;

    if (!res.ok) {
      const errText = await res.text();
      appendMeshyLog({
        slot: assetSlot,
        mode: "live",
        inputMode: brief.inputMode,
        taskId: "none",
        promptHash,
        isFreeRetry,
        creditsUsed: null,
        outcome: `create_failed_http_${res.status}`,
        note: redact(errText),
      });
      return {
        ok: false,
        status: res.status >= 400 && res.status < 600 ? res.status : 502,
        error: `Meshy create HTTP ${res.status}: ${redact(errText)}`,
      };
    }

    const data = (await res.json()) as MeshyTaskView;
    liveMeta.set(data.id, {
      slot: slotId,
      assetSlot,
      inputMode: brief.inputMode,
      promptHash,
      pristinePrompt: pristine,
      isFreeRetry,
    });

    const task: MeshyTaskView = {
      ...data,
      meta: {
        mode: "live",
        slot: slotId,
        assetSlot,
        inputMode: brief.inputMode,
        promptHash,
        pristinePrompt: pristine,
        isFreeRetry,
        retryAfterSec,
      },
    };

    const log = appendMeshyLog({
      slot: assetSlot,
      mode: "live",
      inputMode: brief.inputMode,
      taskId: data.id,
      promptHash,
      isFreeRetry,
      creditsUsed: data.consumed_credits ?? null,
      outcome: "created",
      status: String(data.status || "PENDING"),
    });

    return { ok: true, task, logId: log.id };
  } catch (err) {
    const msg = err instanceof Error ? err.message : "error";
    appendMeshyLog({
      slot: assetSlot,
      mode: "live",
      inputMode: brief.inputMode,
      taskId: "none",
      promptHash,
      isFreeRetry,
      creditsUsed: null,
      outcome: "create_error",
      note: msg.replace(/key[=:]\S+/gi, "[redacted]"),
    });
    return { ok: false, status: 502, error: `Meshy create failed: ${msg}` };
  }
}

function advanceMock(taskId: string): MeshyTaskView | null {
  const store = mockTasks.get(taskId);
  if (!store) return null;
  const now = Date.now();
  if (now >= store.succeedAt) {
    store.task = {
      ...store.task,
      status: "SUCCEEDED",
      progress: 100,
      finished_at: now,
      expires_at: now + 3 * 24 * 60 * 60 * 1000,
      consumed_credits: 0,
      output: {
        model_urls: {
          glb: `https://example.invalid/mock/${store.task.meta?.assetSlot || "Tile"}.glb`,
        },
        thumbnail_url: null,
      },
      meta: {
        ...store.task.meta!,
        retryAfterSec: undefined,
      },
    };
    updateMeshyLogByTask(taskId, {
      status: "SUCCEEDED",
      creditsUsed: 0,
      outcome: "mock_succeeded",
      note: "Mock GLB URL — not a real download",
    });
  } else {
    const pct = Math.min(95, Math.floor(((now - store.createdAt) / (store.succeedAt - store.createdAt)) * 100));
    store.task = {
      ...store.task,
      status: pct < 15 ? "PENDING" : "IN_PROGRESS",
      progress: pct,
      meta: {
        ...store.task.meta!,
        retryAfterSec: 2,
      },
    };
  }
  mockTasks.set(taskId, store);
  return store.task;
}

export async function getMeshyTask(taskId: string): Promise<
  | { ok: true; task: MeshyTaskView }
  | { ok: false; status: number; error: string }
> {
  if (!taskId?.trim()) {
    return { ok: false, status: 400, error: "taskId required" };
  }

  if (taskId.startsWith("mock_meshy_")) {
    const task = advanceMock(taskId);
    if (!task) return { ok: false, status: 404, error: "Unknown mock task" };
    return { ok: true, task };
  }

  if (!getMeshyApiKey()) {
    return { ok: false, status: 404, error: "Unknown task (mock mode — only mock_meshy_* ids)" };
  }

  try {
    const res = await fetch(`${MESHY_BASE}/tasks/${encodeURIComponent(taskId)}`, {
      method: "GET",
      headers: authHeaders(),
      cache: "no-store",
    });
    const retryAfterHeader = res.headers.get("Retry-After");
    const retryAfterSec = retryAfterHeader ? Number(retryAfterHeader) || 5 : 5;

    if (!res.ok) {
      const errText = await res.text();
      return { ok: false, status: res.status, error: `Meshy task HTTP ${res.status}: ${redact(errText)}` };
    }

    const data = (await res.json()) as MeshyTaskView;
    const meta = liveMeta.get(taskId);
    const task: MeshyTaskView = {
      ...data,
      meta: meta
        ? {
            mode: "live",
            ...meta,
            retryAfterSec: data.status === "PENDING" || data.status === "IN_PROGRESS" ? retryAfterSec : undefined,
          }
        : {
            mode: "live",
            slot: "unknown",
            assetSlot: "unknown",
            inputMode: "image-to-3D",
            promptHash: "",
            pristinePrompt: "",
            isFreeRetry: false,
            retryAfterSec: data.status === "PENDING" || data.status === "IN_PROGRESS" ? retryAfterSec : undefined,
          },
    };

    if (data.status === "SUCCEEDED" || data.status === "FAILED" || data.status === "CANCELED") {
      updateMeshyLogByTask(taskId, {
        status: String(data.status),
        creditsUsed: data.consumed_credits ?? null,
        outcome: String(data.status).toLowerCase(),
        note: data.task_error?.message,
      });
    }

    return { ok: true, task };
  } catch (err) {
    const msg = err instanceof Error ? err.message : "error";
    return { ok: false, status: 502, error: `Meshy poll failed: ${msg}` };
  }
}

export type DownloadMeta = {
  taskId: string;
  status: string;
  assetSlot: string;
  glbUrl: string | null;
  thumbnailUrl: string | null;
  expiresAt: number | null;
  consumedCredits: number | null;
  mode: MeshyMode;
  promptHash: string;
  note: string;
};

export async function getMeshyDownload(taskId: string): Promise<
  | { ok: true; download: DownloadMeta }
  | { ok: false; status: number; error: string }
> {
  const polled = await getMeshyTask(taskId);
  if (!polled.ok) return polled;

  const task = polled.task;
  if (task.status !== "SUCCEEDED") {
    return {
      ok: false,
      status: 409,
      error: `Task not ready for download (status=${task.status}, progress=${task.progress})`,
    };
  }

  const glbUrl = task.output?.model_urls?.glb || null;
  const download: DownloadMeta = {
    taskId: task.id,
    status: String(task.status),
    assetSlot: task.meta?.assetSlot || "unknown",
    glbUrl,
    thumbnailUrl: task.output?.thumbnail_url || null,
    expiresAt: task.expires_at ?? null,
    consumedCredits: task.consumed_credits ?? null,
    mode: task.meta?.mode || getMeshyMode(),
    promptHash: task.meta?.promptHash || "",
    note:
      task.meta?.mode === "mock"
        ? "Mock metadata only — no real GLB bytes. Bind MESHY_API_KEY for live downloads."
        : "Signed Meshy GLB URL — download before expires_at. Draft for Blender cleanup; not Unity-wired yet.",
  };

  if (!glbUrl) {
    return { ok: false, status: 502, error: "SUCCEEDED but no GLB URL in output.model_urls" };
  }

  updateMeshyLogByTask(taskId, {
    outcome: "download_ready",
    note: `glb for ${download.assetSlot}`,
  });

  return { ok: true, download };
}

/** Exported for UI defaults / docs. */
export function previewPristinePrompt(brief: LockedBrief): string {
  return formatPristinePrompt(brief);
}
