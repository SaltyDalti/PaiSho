/** Unity asset surface for Harmonic Journey / PaiSho — Gemini ingest & export targets. */

export type AssetKind =
  | "glb"
  | "png"
  | "jpg"
  | "mat-spec"
  | "prefab-note"
  | "sprite"
  | "atlas";

export type UnitySlot = {
  id: string;
  label: string;
  category:
    | "piece"
    | "board"
    | "scene"
    | "material"
    | "ui"
    | "prefab"
    | "atmosphere";
  /** Preferred deliverable formats Gemini / art agents should emit. */
  formats: AssetKind[];
  /** Stable Unity path or Resources key. Do not rename without a code PR. */
  unityPath: string;
  notes: string;
  recommendedSize?: string;
};

export const PIECE_KEYS = [
  { type: "Jasmine", key: "Tile_Jasmine", garden: "white" as const },
  { type: "Lily", key: "Tile_Lily", garden: "white" as const },
  { type: "Jade", key: "Tile_Jade", garden: "white" as const },
  { type: "Rose", key: "Tile_Rose", garden: "red" as const },
  { type: "Chrysanthemum", key: "Tile_Chrys", garden: "red" as const },
  { type: "Rhododendron", key: "Tile_Rhod", garden: "red" as const },
  { type: "Boat", key: "Tile_Boat", garden: "accent" as const },
  { type: "Rock", key: "Tile_Rock", garden: "accent" as const },
  { type: "Knotweed", key: "Tile_Knot", garden: "accent" as const },
  { type: "Wheel", key: "Tile_Wheel", garden: "accent" as const },
  { type: "Lotus", key: "Tile_Lotus", garden: "special" as const },
  { type: "Orchid", key: "Tile_Orchid", garden: "special" as const },
] as const;

export const PALETTE = {
  lightGardenWood: "#E4CF9A",
  darkGardenWood: "#5C3A22",
  neutralPathWood: "#D8C08A",
  whiteCeramic: "#F4F0EA",
  redTerracotta: "#9E4A38",
  hinoki: "#E8D4A8",
  uiCream: "#FDFCF9",
  vermillion: "#C23B22",
  goldPort: "#D4AF37",
} as const;

export const UNITY_SLOTS: UnitySlot[] = [
  ...PIECE_KEYS.map((p) => ({
    id: `piece-${p.key}`,
    label: `${p.type} tile`,
    category: "piece" as const,
    formats: ["glb", "png", "sprite"] as AssetKind[],
    unityPath: `Assets/Resources/PieceVisuals/${p.key}.glb`,
    notes:
      p.garden === "white"
        ? `White-garden ceramic disc (~${PALETTE.whiteCeramic}); icon/inlay identifies species. Prefer GLB drop-in; PNG/sprite for icon sheets & transparent overlays.`
        : p.garden === "red"
          ? `Red-garden terracotta disc (~${PALETTE.redTerracotta}); icon/inlay identifies species. Prefer GLB; PNG/sprite for icon sheets.`
          : `Accent/special — readable neutrals; keep silhouette at tray + board scale.`,
    recommendedSize: "Tile icon/albedo 1024² PNG (RGBA for sprites); mesh GLB matching existing slot",
  })),
  {
    id: "board-mesh",
    label: "Board mesh",
    category: "board",
    formats: ["glb"],
    unityPath: "Assets/Resources/Board/Board.glb",
    notes: "Circular tea-house board; light/dark gardens, neutral paths, ports. Do not renumber lattice.",
  },
  {
    id: "player-stand",
    label: "Player stand",
    category: "board",
    formats: ["glb"],
    unityPath: "Assets/Resources/Board/PlayerStand.glb",
    notes: "Racks/stands that seat hand trays.",
  },
  {
    id: "board-photo",
    label: "Board photo / reference albedo",
    category: "board",
    formats: ["png", "jpg"],
    unityPath: "Assets/Resources/BoardPhoto.png",
    notes: "Large board reference / photo texture used by tooling and presentation.",
    recommendedSize: "2K–4K albedo; power-of-two preferred",
  },
  {
    id: "scene-dark-oak",
    label: "Dark oak wood texture",
    category: "scene",
    formats: ["png", "jpg"],
    unityPath: "Assets/Resources/Scene/dark_oak.png",
    notes: "Wood albedo for stands / props.",
    recommendedSize: "1024²–2048²",
  },
  {
    id: "scene-dark-wood",
    label: "Dark wood texture",
    category: "scene",
    formats: ["jpg", "png"],
    unityPath: "Assets/Resources/Scene/dark_wood.jpg",
    notes: "Secondary wood albedo.",
    recommendedSize: "1024²–2048²",
  },
  {
    id: "scene-tatami-blue",
    label: "Light blue tatami",
    category: "scene",
    formats: ["png"],
    unityPath: "Assets/Resources/Scene/Light_Blue_Tatami.png",
    notes: "Floor atmosphere texture.",
  },
  {
    id: "scene-tatami-black",
    label: "Black tatami",
    category: "scene",
    formats: ["png"],
    unityPath: "Assets/Resources/Scene/Black_Tatami.png",
    notes: "Floor atmosphere texture.",
  },
  {
    id: "skybox",
    label: "Cute skybox / cubemap faces",
    category: "atmosphere",
    formats: ["png", "mat-spec"],
    unityPath: "Assets/Materials/Cute Skybox/ + Assets/Resources/Scene/CuteSkybox.mat",
    notes: "Cubemap faces (px/nx/py/ny/pz/nz) + URP skybox material.",
    recommendedSize: "2K faces",
  },
  {
    id: "ui-sprites",
    label: "HUD chrome sprites",
    category: "ui",
    formats: ["png", "sprite", "atlas"],
    unityPath: "Optional PNG sprites; JapaneseTheme draws much UI procedurally",
    notes:
      "Title card, dock, turn pill, scrim, results. Warm cream/sky/coral — not purple-on-white. Supply palette + optional transparent PNGs.",
    recommendedSize: "Atlas or 256–512 control heights; RGBA",
  },
  {
    id: "material-specs",
    label: "Wood / ceramic material specs",
    category: "material",
    formats: ["mat-spec"],
    unityPath: "WoodTheme / MaterialManager (runtime URP Lit)",
    notes: "Base color + smoothness + metallic. Code builds materials; deliver hex/smoothness sheets.",
  },
  {
    id: "teahouse-props",
    label: "Tea-house props",
    category: "prefab",
    formats: ["glb", "prefab-note"],
    unityPath: "Assets/Prefabs/TeaHouse/* (fbx sources today)",
    notes: "Lanterns, table, tatami mat, structure — keep board as hero.",
  },
];

export const FORMAT_GUIDE = [
  {
    kind: "glb" as const,
    title: "GLB meshes",
    unityConsumes: "Resources PieceVisuals / Board loaders",
    geminiRole: "Describe briefs; export authored meshes separately. Pipeline stores briefs + PNG concept sheets.",
  },
  {
    kind: "png" as const,
    title: "PNG albedo / sprites",
    unityConsumes: "Resources/Scene, BoardPhoto, optional UI sprites (RGBA)",
    geminiRole: "Primary image-gen export. Transparent tile icons & overlays.",
  },
  {
    kind: "jpg" as const,
    title: "JPG wood / photo textures",
    unityConsumes: "dark_wood.jpg and photo-style board refs",
    geminiRole: "Opaque albedo sheets when alpha not needed.",
  },
  {
    kind: "sprite" as const,
    title: "Transparent tile sprites",
    unityConsumes: "UI / tray icon overlays; future atlas",
    geminiRole: "RGBA PNG with clear background; square frame.",
  },
  {
    kind: "mat-spec" as const,
    title: "Material specs",
    unityConsumes: "WoodTheme / MaterialManager URP Lit params",
    geminiRole: "JSON/text: baseColor hex, smoothness, metallic.",
  },
];

export const AUDIO_NOTE =
  "No gameplay audio assets found under Assets/ (no wav/mp3/ogg). Audio is out of scope for this pipeline until a sound pass is opened.";
