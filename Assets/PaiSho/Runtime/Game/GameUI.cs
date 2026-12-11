using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;
using PaiSho.UI;
using PaiSho;

namespace PaiSho.Game
{
    /// <summary>Minimal floating HUD — warm cream pills, centered dock, no full-screen bars.</summary>
    [DefaultExecutionOrder(50)]
    public class GameUI : MonoBehaviour
    {
        private static GameUI instance;
        private static readonly List<RaycastResult> RaycastScratch = new();

        /// <summary>True when the pointer is over any raycasting HUD graphic (mouse or touch).</summary>
        public static bool IsPointerOverHud => instance != null && instance.IsPointerOverHudInternal();

        /// <summary>True while title, end card, pass scrim, or a modal sheet should block board/tray input.</summary>
        public static bool IsBlockingBoardInput =>
            IsPassScrimShowing ||
            (TitleMenu.Instance != null && TitleMenu.Instance.IsOpen) ||
            (instance != null && instance.IsModalSheetOpen()) ||
            (GameStateManager.Instance != null && GameStateManager.Instance.IsEndPhase());

        /// <summary>True while the hotseat pass-device scrim blocks board/tray input.</summary>
        public static bool IsPassScrimShowing { get; private set; }

        private TextMeshProUGUI metaLine;
        private TextMeshProUGUI youLine;
        private TextMeshProUGUI oppLine;
        private TextMeshProUGUI contextLine;
        private TextMeshProUGUI toastLine;
        private TextMeshProUGUI endTitle;
        private TextMeshProUGUI endBody;
        private TextMeshProUGUI logBody;
        private TextMeshProUGUI guideBody;
        private TextMeshProUGUI echoTitle;
        private TextMeshProUGUI passScrimText;

        private RectTransform toastRect;
        private Vector2 toastRestPosition;
        private CanvasGroup toastGroup;
        private Image toastBackground;
        private RectTransform dockRow;
        private CanvasGroup endScreenGroup;
        private CanvasGroup hudCanvasGroup;
        private RectTransform guideSheet;
        private RectTransform logSheet;
        private RectTransform echoSheet;
        private RectTransform echoButtonRow;
        private RectTransform menuSheet;
        private RectTransform sheetBackdrop;
        private RectTransform passScrimSheet;
        private RectTransform safeArea;
        private RectTransform metaPill;
        private RectTransform scorePill;
        private RectTransform contextPill;

        private HudButton passButton;
        private TextMeshProUGUI passButtonLabel;
        private HudButton extraMoveButton;
        private HudButton reviveButton;
        private HudButton freezeButton;
        private HudButton rotateButton;
        private HudButton menuButton;
        private HudButton playAgainButton;
        private HudButton titleButton;
        private Slider volumeMenuSlider;

        private readonly List<(TextMeshProUGUI text, float baseSize)> scalableTexts = new();
        private readonly List<(TextMeshProUGUI text, Func<string> label)> menuToggleLabels = new();

        private bool showGuide;
        private bool showLog;
        private bool hudReady;
        private Player lastBannerPlayer = (Player)(-1);
        private int lastBannerTurn;
        private string lastEchoSignature = "";
        private int lastHostRingThreat = -1;
        private int lastOppRingThreat = -1;
        private int lastHotseatTurnNumber = -1;
        private Player passScrimSeat = Player.Host;
        private float forfeitArmedUntil;
        private int lastSafeAreaScreenWidth = -1;
        private int lastSafeAreaScreenHeight = -1;
        private bool lastAppliedLargerHudType;

        private void Awake()
        {
            instance = this;
            EnsureEventSystem();
            HudDesignSystem.EnsureDefaultFont();
            BuildHud();
            hudReady = true;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        /// <summary>Called from soft match reset so hotseat scrim / sheet state cannot stick across games.</summary>
        public static void NotifyMatchReset()
        {
            if (instance == null)
                return;

            instance.HidePassScrim();
            instance.lastHotseatTurnNumber = -1;
            instance.showGuide = false;
            instance.showLog = false;
            if (instance.menuSheet != null)
                instance.menuSheet.gameObject.SetActive(false);
            instance.RefreshSheetBackdrop();
        }

        private void LateUpdate()
        {
            if (!hudReady || GameManager.Instance == null || ReserveManager.Instance == null)
                return;

            RefreshSafeAreaIfChanged();
            ApplyHudTypeScaleIfChanged();
            ApplyTitleVisibility();

            if (TitleMenu.Instance != null && TitleMenu.Instance.IsOpen)
                return;

            if (GameStateManager.Instance != null && GameStateManager.Instance.IsEndPhase())
            {
                HidePassScrim();
                if (menuSheet != null)
                    menuSheet.gameObject.SetActive(false);
                showGuide = false;
                showLog = false;
                RefreshSheetBackdrop();
                ShowEndScreen();
                return;
            }

            HideEndScreen();
            RefreshHud();
            ClampTopPillWidths();
            RefreshSheetBackdrop();
            RefreshToast();
            RefreshEchoChooser();
        }

        private void ClampTopPillWidths()
        {
            ClampRectWidth(metaPill, 420f);
            ClampRectWidth(scorePill, 380f);
            ClampRectWidth(contextPill, GetContextMaxWidth());
        }

        private static float GetContextMaxWidth()
        {
            // Portrait / narrow: keep the coach strip from spanning the whole garden.
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.6f;
            if (aspect < 0.75f)
                return 300f;
            if (aspect < 1.05f)
                return 360f;
            if (aspect < 1.35f)
                return 420f;
            return 480f;
        }

        private static void ClampRectWidth(RectTransform rect, float maxWidth)
        {
            if (rect == null)
                return;

            Vector2 size = rect.sizeDelta;
            if (size.x > maxWidth)
            {
                size.x = maxWidth;
                rect.sizeDelta = size;
            }
        }

        private void ApplyTitleVisibility()
        {
            if (hudCanvasGroup == null)
                return;

            bool titleOpen = TitleMenu.Instance != null && TitleMenu.Instance.IsOpen;
            hudCanvasGroup.alpha = titleOpen ? 0f : 1f;
            hudCanvasGroup.blocksRaycasts = !titleOpen;
            hudCanvasGroup.interactable = !titleOpen;
        }

        private bool IsModalSheetOpen()
        {
            return (menuSheet != null && menuSheet.gameObject.activeSelf) ||
                   showGuide ||
                   showLog ||
                   (echoSheet != null && echoSheet.gameObject.activeSelf);
        }

        private bool IsPointerOverHudInternal()
        {
            if (EventSystem.current == null)
                return false;

            if (IsModalSheetOpen() || IsPassScrimShowing)
                return true;

            // Prefer a real UI raycast so touch/WebGL finger ids work (bare IsPointerOverGameObject often lies).
            var eventData = new PointerEventData(EventSystem.current)
            {
                position = ReadPointerScreenPosition()
            };
            RaycastScratch.Clear();
            EventSystem.current.RaycastAll(eventData, RaycastScratch);
            for (int i = 0; i < RaycastScratch.Count; i++)
            {
                var go = RaycastScratch[i].gameObject;
                if (go != null && go.GetComponentInParent<Canvas>() != null)
                    return true;
            }

            return false;
        }

        private static Vector2 ReadPointerScreenPosition()
        {
            if (UnityEngine.InputSystem.Touchscreen.current != null &&
                UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed)
            {
                return UnityEngine.InputSystem.Touchscreen.current.primaryTouch.position.ReadValue();
            }

            if (UnityEngine.InputSystem.Mouse.current != null)
                return UnityEngine.InputSystem.Mouse.current.position.ReadValue();

            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildHud()
        {
            Canvas canvas = HudBuilder.EnsureCanvas(transform, "GameHud");
            hudCanvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            safeArea = HudBuilder.Stretch(canvas.transform, "SafeArea");
            ApplySafeArea();

            BuildSheetBackdrop(safeArea);
            BuildTopPills(safeArea);
            BuildContextPill(safeArea);
            BuildDock(safeArea);
            BuildToast(safeArea);
            BuildSheets(safeArea);
            BuildMenuSheet(safeArea);
            BuildEchoChooser(safeArea);
            BuildEndScreen(safeArea);
            BuildPassScrim(safeArea);
        }

        private void BuildSheetBackdrop(RectTransform safe)
        {
            sheetBackdrop = HudBuilder.Stretch(safe, "SheetBackdrop");
            HudBuilder.AddSlicedImage(sheetBackdrop, null, new Color(0.04f, 0.05f, 0.08f, 0.45f), raycast: true);
            var button = sheetBackdrop.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(CloseModalSheets);
            sheetBackdrop.gameObject.SetActive(false);
            sheetBackdrop.SetAsFirstSibling();
        }

        private void CloseModalSheets()
        {
            showGuide = false;
            showLog = false;
            if (menuSheet != null)
                menuSheet.gameObject.SetActive(false);
            RefreshSheetBackdrop();
        }

        private void RefreshSheetBackdrop()
        {
            if (sheetBackdrop == null)
                return;

            bool open = IsModalSheetOpen();
            sheetBackdrop.gameObject.SetActive(open);
            if (open)
            {
                // Keep backdrop under sheets but above board chrome.
                sheetBackdrop.SetAsFirstSibling();
                if (menuSheet != null && menuSheet.gameObject.activeSelf)
                    menuSheet.SetAsLastSibling();
                if (showGuide && guideSheet != null)
                    guideSheet.SetAsLastSibling();
                if (showLog && logSheet != null)
                    logSheet.SetAsLastSibling();
                if (echoSheet != null && echoSheet.gameObject.activeSelf)
                    echoSheet.SetAsLastSibling();
            }
        }

        /// <summary>Anchors the HUD root to the device safe area (notches / rounded corners), plus fixed breathing room.</summary>
        private void ApplySafeArea()
        {
            HudBuilder.ApplySafeArea(safeArea);
            lastSafeAreaScreenWidth = Screen.width;
            lastSafeAreaScreenHeight = Screen.height;
            RefreshContextPillLayout();
        }

        private void RefreshContextPillLayout()
        {
            if (contextPill == null)
                return;

            float maxWidth = GetContextMaxWidth();
            CapPillWidth(contextPill, maxWidth);
            Vector2 size = contextPill.sizeDelta;
            size.x = Mathf.Min(size.x > 0f ? size.x : maxWidth, maxWidth);
            contextPill.sizeDelta = size;
            // Sit just above the dock; portrait uses a tighter stack so the host tray stays clear.
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.6f;
            float lift = aspect < 1.05f ? HudDesignSystem.DockHeight + 18f : HudDesignSystem.DockHeight + 28f;
            contextPill.anchoredPosition = new Vector2(0f, lift);
        }

        private void RefreshSafeAreaIfChanged()
        {
            if (Screen.width != lastSafeAreaScreenWidth || Screen.height != lastSafeAreaScreenHeight)
                ApplySafeArea();
        }

        private void BuildTopPills(RectTransform safe)
        {
            metaPill = HudBuilder.CreatePill(safe, "Meta", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f));
            // Prefer grow-to-content, but never let the meta strip cover half the board.
            var metaFitter = metaPill.GetComponent<ContentSizeFitter>();
            if (metaFitter != null)
                metaFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            metaPill.sizeDelta = new Vector2(320f, HudDesignSystem.PillHeight);
            CapPillWidth(metaPill, 420f);
            metaLine = HudBuilder.AddPillText(metaPill, "Opening | Turn 1", 18f, HudDesignSystem.TextPrimary, FontStyles.Bold);
            metaLine.overflowMode = TextOverflowModes.Ellipsis;
            RegisterScalableText(metaLine, 18f);

            // You-first stats pill: your line reads bold/full-size, opponent's is a quieter second line.
            scorePill = HudBuilder.CreateRect(
                safe, "Score", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(260f, HudDesignSystem.PillHeight));
            HudBuilder.AddSlicedImage(scorePill, HudDesignSystem.PillSprite, Color.white);
            CapPillWidth(scorePill, 380f);
            var scoreFitter = scorePill.gameObject.AddComponent<ContentSizeFitter>();
            scoreFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            scoreFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scorePill.sizeDelta = new Vector2(280f, HudDesignSystem.PillHeight);
            var scoreLayout = scorePill.gameObject.AddComponent<VerticalLayoutGroup>();
            scoreLayout.padding = new RectOffset(16, 16, 8, 8);
            scoreLayout.spacing = 2f;
            scoreLayout.childAlignment = TextAnchor.MiddleRight;
            scoreLayout.childControlWidth = true;
            scoreLayout.childControlHeight = true;
            scoreLayout.childForceExpandWidth = false;
            scoreLayout.childForceExpandHeight = false;

            var youRt = HudBuilder.CreateRect(scorePill, "You", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            youLine = HudBuilder.CreateText(youRt, "You  0 pts", 17f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.MidlineRight);
            youLine.textWrappingMode = TextWrappingModes.NoWrap;
            youLine.overflowMode = TextOverflowModes.Ellipsis;
            youRt.gameObject.AddComponent<LayoutElement>().minWidth = 40f;
            RegisterScalableText(youLine, 17f);

            var oppRt = HudBuilder.CreateRect(scorePill, "Opponent", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            oppLine = HudBuilder.CreateText(oppRt, "Opponent  0 pts", 13f, FontStyles.Normal, HudDesignSystem.TextSecondary, TextAlignmentOptions.MidlineRight);
            oppLine.textWrappingMode = TextWrappingModes.NoWrap;
            oppLine.overflowMode = TextOverflowModes.Ellipsis;
            oppRt.gameObject.AddComponent<LayoutElement>().minWidth = 40f;
            RegisterScalableText(oppLine, 13f);
        }

        private static void CapPillWidth(RectTransform pill, float maxWidth)
        {
            if (pill == null)
                return;

            var layout = pill.gameObject.GetComponent<LayoutElement>();
            if (layout == null)
                layout = pill.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = maxWidth;
            layout.flexibleWidth = 0f;
        }

        private void RegisterScalableText(TextMeshProUGUI text, float baseSize)
        {
            if (text != null)
                scalableTexts.Add((text, baseSize));
        }

        private void BuildContextPill(RectTransform safe)
        {
            float maxWidth = GetContextMaxWidth();
            contextPill = HudBuilder.CreatePill(
                safe,
                "Context",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, HudDesignSystem.DockHeight + 28f),
                Mathf.Min(320f, maxWidth));
            // Keep context narrower than MaxDockWidth so it does not dominate the lower garden on phones.
            contextPill.sizeDelta = new Vector2(maxWidth, HudDesignSystem.PillHeight);
            CapPillWidth(contextPill, maxWidth);
            var fitter = contextPill.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            contextLine = HudBuilder.AddPillText(contextPill, "Tap a tile or drag from your rack.", 16f, HudDesignSystem.TextSecondary);
            contextLine.textWrappingMode = TextWrappingModes.Normal;
            contextLine.overflowMode = TextOverflowModes.Ellipsis;
            RegisterScalableText(contextLine, 16f);
            RefreshContextPillLayout();
        }

        private void BuildDock(RectTransform safe)
        {
            var dock = HudBuilder.CreateRect(
                safe,
                "Dock",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 8f),
                new Vector2(HudDesignSystem.MaxDockWidth, HudDesignSystem.DockHeight + 12f));

            HudBuilder.AddSlicedImage(dock, HudDesignSystem.PanelSprite, Color.white);

            var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(dock, false);
            dockRow = row.GetComponent<RectTransform>();
            dockRow.anchorMin = Vector2.zero;
            dockRow.anchorMax = Vector2.one;
            dockRow.offsetMin = new Vector2(10f, 6f);
            dockRow.offsetMax = new Vector2(-10f, -6f);

            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            // Guide / Log / Clear / AI live inside the Menu sheet — keeps the dock touch-friendly on phones.
            passButton = HudBuilder.CreateDockButton(row.transform, "Pass", false, OnPassOrEndTurnClicked);
            passButtonLabel = passButton.GetComponentInChildren<TextMeshProUGUI>();
            extraMoveButton = HudBuilder.CreateDockButton(row.transform, "Extra Move", false, OnExtraMoveClicked);
            reviveButton = HudBuilder.CreateDockButton(row.transform, "Revive", false, () =>
                GameInputController.Instance?.BeginMomentumMode(MomentumSpendMode.Revive));
            freezeButton = HudBuilder.CreateDockButton(row.transform, "Freeze", false, () =>
                GameInputController.Instance?.BeginMomentumMode(MomentumSpendMode.Freeze));
            rotateButton = HudBuilder.CreateDockButton(row.transform, "Rotate", false, () =>
            {
                Player current = GameManager.Instance.GetCurrentPlayer();
                TileSelector.Instance?.TryRotateWheel(current, GameInputController.Instance.SelectedBoardPiece);
            });
            menuButton = HudBuilder.CreateDockButton(row.transform, "Menu", false, ToggleMenuSheet);

            // Portfolio core HUD: hide momentum dock until house extras are restored.
            bool houseExtras = MatchRules.HouseExtrasEnabled;
            if (extraMoveButton != null)
                extraMoveButton.gameObject.SetActive(houseExtras);
            if (reviveButton != null)
                reviveButton.gameObject.SetActive(houseExtras);
            if (freezeButton != null)
                freezeButton.gameObject.SetActive(houseExtras);
        }

        private static void OnExtraMoveClicked()
        {
            if (GameManager.Instance == null)
                return;

            Player current = GameManager.Instance.GetCurrentPlayer();
            if (!GameManager.Instance.TryGrantExtraMove(current))
                GameplayFeedback.Show("Can't buy Extra Move right now.");
        }

        private void ToggleMenuSheet()
        {
            if (menuSheet == null)
                return;

            bool open = !menuSheet.gameObject.activeSelf;
            menuSheet.gameObject.SetActive(open);
            if (open)
            {
                showGuide = false;
                showLog = false;
                RefreshMenuLabels();
            }

            RefreshSheetBackdrop();
        }

        private static void OnPassOrEndTurnClicked()
        {
            if (GameManager.Instance == null)
                return;

            GameManager.Instance.PassTurn();
        }

        private void OnLogClicked()
        {
            showLog = !showLog;

            if (GameLogManager.Instance == null)
            {
                GameplayFeedback.Show("No game log yet.");
                return;
            }

            string path = GameLogManager.Instance.ExportMatchLog("hud-log");
            if (string.IsNullOrEmpty(path))
            {
                GameplayFeedback.Show("Couldn't save match log.");
                return;
            }

            string fileName = Path.GetFileName(path);
            GameplayFeedback.Show($"Saved {fileName}", 4f);
        }

        private void BuildToast(RectTransform safe)
        {
            // Mid-upper banner: illegal-move reasons must read clearly (not a thin letterbox line).
            var toast = HudBuilder.CreateRect(
                safe,
                "Toast",
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -HudDesignSystem.PillHeight - 28f),
                new Vector2(680f, 88f));

            toastBackground = HudBuilder.AddSlicedImage(
                toast, HudDesignSystem.PanelSprite, HudDesignSystem.ToastInfo);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastRect = toast;
            toastRestPosition = toast.anchoredPosition;

            var label = HudBuilder.CreateRect(toast, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            label.offsetMin = new Vector2(22f, 14f);
            label.offsetMax = new Vector2(-22f, -14f);
            toastLine = HudBuilder.CreateText(label, "", 19f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.Center);
            toastLine.textWrappingMode = TextWrappingModes.Normal;
            toastLine.overflowMode = TextOverflowModes.Ellipsis;
            RegisterScalableText(toastLine, 19f);
        }

        private void BuildSheets(RectTransform safe)
        {
            string guideBodyText = MatchRules.HouseExtrasEnabled
                ? "Gold lines - harmony\nBlue dots - legal moves\nRed - captures\nVermillion - ports\n\n" +
                  "Momentum: tap Extra Move before you move to spend M for a second move\n" +
                  "Revive / Freeze spend Momentum and end the turn\n" +
                  "Echo: at 10 revival points choose which Ghost flower returns\n" +
                  "Wilt: idle flowers fade — Revive them with Momentum\n" +
                  "Knotweed: adjacent enemy flowers are drained (cannot move)\n" +
                  "Boat: tap flower to load, U / empty space to unload\n" +
                  "Wheel: select then Rotate\n" +
                  "Ring: close a harmony chain around Mid to win"
                : "Gold lines - harmony\nBlue dots - legal moves\nRed - captures\nVermillion - ports\n\n" +
                  "Place or move one tile per turn\n" +
                  "Knotweed: adjacent enemy flowers are drained (cannot move)\n" +
                  "Boat: tap flower to load, U / empty space to unload\n" +
                  "Wheel: select then Rotate\n" +
                  "Ring: close a harmony chain around Mid to win";

            // Short safe heights (phones): keep sheets below top pills and above the dock.
            float sheetCap = Mathf.Max(240f, Screen.safeArea.height - HudDesignSystem.DockHeight - HudDesignSystem.PillHeight - 96f);
            float guideHeight = Mathf.Clamp(Screen.safeArea.height * 0.42f, 280f, Mathf.Min(420f, sheetCap));
            float logHeight = Mathf.Clamp(Screen.safeArea.height * 0.36f, 240f, Mathf.Min(360f, sheetCap));

            guideSheet = BuildSheet(safe, "GuideSheet", guideHeight,
                "Field guide",
                guideBodyText,
                out guideBody);
            RegisterScalableText(guideBody, 15f);

            logSheet = BuildSheet(safe, "LogSheet", logHeight, "Move log", "", out logBody);
            RegisterScalableText(logBody, 15f);
        }

        private void BuildEchoChooser(RectTransform safe)
        {
            echoSheet = HudBuilder.CreateRect(
                safe,
                "EchoChooser",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, HudDesignSystem.DockHeight + 118f),
                new Vector2(HudDesignSystem.MaxDockWidth, 88f));

            HudBuilder.AddSlicedImage(echoSheet, HudDesignSystem.PanelSprite, Color.white, raycast: true);

            var titleRt = HudBuilder.CreateRect(
                echoSheet, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 28f));
            titleRt.offsetMin = new Vector2(14f, -28f);
            titleRt.offsetMax = new Vector2(-14f, -4f);
            echoTitle = HudBuilder.CreateText(
                titleRt, "Choose Echo", 16f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.MidlineLeft);
            RegisterScalableText(echoTitle, 16f);

            var rowGo = new GameObject("EchoButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(echoSheet, false);
            echoButtonRow = rowGo.GetComponent<RectTransform>();
            echoButtonRow.anchorMin = new Vector2(0f, 0f);
            echoButtonRow.anchorMax = new Vector2(1f, 1f);
            echoButtonRow.offsetMin = new Vector2(10f, 8f);
            echoButtonRow.offsetMax = new Vector2(-10f, -32f);

            var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            echoSheet.gameObject.SetActive(false);
        }

        private static RectTransform BuildSheet(RectTransform safe, string name, float height, string title, string body, out TextMeshProUGUI bodyText)
        {
            var sheet = HudBuilder.CreateRect(
                safe,
                name,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, HudDesignSystem.DockHeight + 20f),
                new Vector2(HudDesignSystem.MaxDockWidth, height));

            HudBuilder.AddSlicedImage(sheet, HudDesignSystem.PanelSprite, Color.white, raycast: true);

            var titleRt = HudBuilder.CreateRect(sheet, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 36f));
            titleRt.offsetMin = new Vector2(16f, -36f);
            titleRt.offsetMax = new Vector2(-16f, 0f);
            HudBuilder.CreateText(titleRt, title, 18f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.MidlineLeft);

            var bodyRt = HudBuilder.CreateRect(sheet, "Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bodyRt.offsetMin = new Vector2(16f, 12f);
            bodyRt.offsetMax = new Vector2(-16f, -44f);
            bodyText = HudBuilder.CreateText(bodyRt, body, 15f, FontStyles.Normal, HudDesignSystem.TextSecondary, TextAlignmentOptions.TopLeft);

            sheet.gameObject.SetActive(false);
            return sheet;
        }

        private void BuildMenuSheet(RectTransform safe)
        {
            // Stretch between dock and top chrome so Forfeit / Title / Close stay reachable via scroll.
            menuSheet = HudBuilder.CreateRect(
                safe,
                "MenuSheet",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            menuSheet.offsetMin = new Vector2(-210f, HudDesignSystem.DockHeight + 24f);
            menuSheet.offsetMax = new Vector2(210f, -(HudDesignSystem.PillHeight + 16f));

            HudBuilder.AddSlicedImage(menuSheet, HudDesignSystem.PanelSprite, Color.white, raycast: true);

            var titleRt = HudBuilder.CreateRect(menuSheet, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 36f));
            titleRt.offsetMin = new Vector2(16f, -36f);
            titleRt.offsetMax = new Vector2(-16f, 0f);
            var menuTitle = HudBuilder.CreateText(titleRt, "Menu", 18f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.MidlineLeft);
            RegisterScalableText(menuTitle, 18f);

            var scrollGo = new GameObject("MenuScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(menuSheet, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(8f, 12f);
            scrollRt.offsetMax = new Vector2(-8f, -40f);
            var scrollImage = scrollGo.GetComponent<Image>();
            scrollImage.color = new Color(0f, 0f, 0f, 0.01f);
            scrollImage.raycastTarget = true;

            var listGo = new GameObject("MenuList", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            listGo.transform.SetParent(scrollGo.transform, false);
            var listRt = listGo.GetComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0f, 1f);
            listRt.anchorMax = new Vector2(1f, 1f);
            listRt.pivot = new Vector2(0.5f, 1f);
            listRt.anchoredPosition = Vector2.zero;
            listRt.sizeDelta = new Vector2(0f, 0f);

            var listLayout = listGo.GetComponent<VerticalLayoutGroup>();
            listLayout.padding = new RectOffset(6, 6, 4, 4);
            listLayout.spacing = 8f;
            listLayout.childAlignment = TextAnchor.UpperCenter;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;

            var listFitter = listGo.GetComponent<ContentSizeFitter>();
            listFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            listFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = listRt;
            scroll.viewport = scrollRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            AddMenuToggleRow(listGo.transform, "Mute", () => GameSession.Muted ? "On" : "Off", () => GameSession.Muted = !GameSession.Muted);
            // MasterVolume gates AudioListener (piece / UI SFX). No music bed ships yet — label as Sound.
            AddMenuSliderRow(listGo.transform, "Sound");
            AddMenuToggleRow(listGo.transform, "Colorblind Assist", () => GameSession.ColorblindAssist ? "On" : "Off", () => GameSession.ColorblindAssist = !GameSession.ColorblindAssist);
            AddMenuToggleRow(listGo.transform, "Reduce Motion", () => GameSession.ReduceMotion ? "On" : "Off", () => GameSession.ReduceMotion = !GameSession.ReduceMotion);
            AddMenuToggleRow(listGo.transform, "Larger HUD Text", () => GameSession.LargerHudType ? "On" : "Off", () => GameSession.LargerHudType = !GameSession.LargerHudType);
            AddMenuActionRow(listGo.transform, "Field Guide", () =>
            {
                showGuide = !showGuide;
                menuSheet.gameObject.SetActive(false);
                RefreshSheetBackdrop();
            });
            AddMenuActionRow(listGo.transform, "Move Log", () =>
            {
                OnLogClicked();
                menuSheet.gameObject.SetActive(false);
                RefreshSheetBackdrop();
            });
            AddMenuActionRow(listGo.transform, "Clear Selection", () => GameInputController.Instance?.ClearSelection());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            AddMenuActionRow(listGo.transform, "Toggle AI Opponent", () =>
                AiController.Instance?.SetAiEnabled(!AiController.Instance.IsAiEnabled));
#endif
            AddMenuActionRow(listGo.transform, "Forfeit Match", OnForfeitClicked);
            AddMenuActionRow(listGo.transform, "Return to Title", OnReturnToTitleClicked);
            AddMenuActionRow(listGo.transform, "Close", () =>
            {
                menuSheet.gameObject.SetActive(false);
                RefreshSheetBackdrop();
            });

            menuSheet.gameObject.SetActive(false);
        }

        private void AddMenuToggleRow(Transform parent, string title, Func<string> stateText, Action onToggle)
        {
            var button = HudBuilder.CreateDockButton(parent, $"{title}: {stateText()}", false, () =>
            {
                onToggle();
                RefreshMenuLabels();
            });
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            RegisterScalableText(text, 17f);
            menuToggleLabels.Add((text, () => $"{title}: {stateText()}"));
        }

        private void AddMenuActionRow(Transform parent, string label, Action onClick)
        {
            var button = HudBuilder.CreateDockButton(parent, label, false, onClick);
            RegisterScalableText(button.GetComponentInChildren<TextMeshProUGUI>(), 17f);
        }

        private void AddMenuSliderRow(Transform parent, string label)
        {
            var rowGo = new GameObject($"{label}Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLayoutElement = rowGo.GetComponent<LayoutElement>();
            rowLayoutElement.preferredHeight = HudDesignSystem.TouchMin;
            rowLayoutElement.minHeight = HudDesignSystem.TouchMin;

            var rowLayout = rowGo.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 10f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = true;

            var labelRt = HudBuilder.CreateRect(rowGo.transform, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var labelText = HudBuilder.CreateText(labelRt, label, 16f, FontStyles.Normal, HudDesignSystem.TextSecondary, TextAlignmentOptions.MidlineLeft);
            labelRt.gameObject.AddComponent<LayoutElement>().minWidth = 90f;
            RegisterScalableText(labelText, 16f);

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(rowGo.transform, false);
            sliderGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

            var slider = sliderGo.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = GameSession.MasterVolume;
            slider.onValueChanged.AddListener(v =>
            {
                GameSession.MasterVolume = v;
                if (GameSession.Muted && v > 0.01f)
                    GameSession.Muted = false;
                RefreshMenuLabels();
            });

            // Thin track + fill + handle — avoid a solid blue bar reading as a dock button.
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(sliderGo.transform, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.35f);
            bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.45f, 0.36f, 0.28f, 0.18f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.35f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.65f);
            fillAreaRt.offsetMin = new Vector2(0f, 0f);
            fillAreaRt.offsetMax = new Vector2(-10f, 0f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            StretchFullRect(fill.GetComponent<RectTransform>());
            fill.GetComponent<Image>().color = HudDesignSystem.Accent;
            slider.fillRect = fill.GetComponent<RectTransform>();

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchFullRect(handleArea.GetComponent<RectTransform>());
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(HudDesignSystem.TouchMin, HudDesignSystem.TouchMin);
            handle.GetComponent<Image>().color = HudDesignSystem.AccentStrong;
            slider.handleRect = handleRt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;

            volumeMenuSlider = slider;
        }

        private static void StretchFullRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void RefreshMenuLabels()
        {
            foreach (var entry in menuToggleLabels)
            {
                if (entry.text != null)
                    entry.text.text = entry.label();
            }

            if (volumeMenuSlider != null && Mathf.Abs(volumeMenuSlider.value - GameSession.MasterVolume) > 0.001f)
                volumeMenuSlider.SetValueWithoutNotify(GameSession.MasterVolume);
        }

        private void OnForfeitClicked()
        {
            if (Time.unscaledTime < forfeitArmedUntil)
            {
                menuSheet.gameObject.SetActive(false);
                Player forfeiter = ResolveLocalForfeitPlayer();
                GameManager.Instance?.ForfeitMatch(forfeiter);
                forfeitArmedUntil = 0f;
                return;
            }

            forfeitArmedUntil = Time.unscaledTime + 3f;
            GameplayFeedback.Show("Tap Forfeit Match again to confirm.", 3f);
        }

        private static Player ResolveLocalForfeitPlayer()
        {
            // AI matches: only the human (Host) can forfeit. Hotseat: whoever holds the device.
            if (AiController.Instance != null && AiController.Instance.IsAiEnabled)
                return Player.Host;

            return GameManager.Instance != null ? GameManager.Instance.GetCurrentPlayer() : Player.Host;
        }

        private void OnReturnToTitleClicked()
        {
            menuSheet.gameObject.SetActive(false);
            GameResetService.ResetMatch();
            TitleMenu.Instance?.Show();
        }

        private void BuildPassScrim(RectTransform safe)
        {
            passScrimSheet = HudBuilder.Stretch(safe, "PassScrim");
            HudBuilder.AddSlicedImage(passScrimSheet, null, HudDesignSystem.Scrim, raycast: true);

            var card = HudBuilder.CreateRect(
                passScrimSheet, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(380f, 220f));
            HudBuilder.AddSlicedImage(card, HudDesignSystem.PanelSprite, Color.white);

            var textRt = HudBuilder.CreateRect(card, "Text", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            textRt.offsetMin = new Vector2(20f, 64f);
            textRt.offsetMax = new Vector2(-20f, -16f);
            passScrimText = HudBuilder.CreateText(
                textRt, "Pass the device", 20f, FontStyles.Bold, HudDesignSystem.TextPrimary, TextAlignmentOptions.Center);
            RegisterScalableText(passScrimText, 20f);

            var readyButton = HudBuilder.CreateDockButton(card, "I'm ready", true, HidePassScrim);
            var readyRt = readyButton.GetComponent<RectTransform>();
            readyRt.anchorMin = new Vector2(0.5f, 0f);
            readyRt.anchorMax = new Vector2(0.5f, 0f);
            readyRt.pivot = new Vector2(0.5f, 0f);
            readyRt.anchoredPosition = new Vector2(0f, 16f);
            readyRt.sizeDelta = new Vector2(180f, HudDesignSystem.TouchMin);

            passScrimSheet.gameObject.SetActive(false);
        }

        private void ShowPassScrim(Player upcomingPlayer)
        {
            if (passScrimSheet == null)
                return;

            passScrimSeat = upcomingPlayer;
            string who = upcomingPlayer == Player.Host ? "Host" : "Opponent";
            passScrimText.text = $"Pass the device\n\n{who}'s turn";
            passScrimSheet.gameObject.SetActive(true);
            IsPassScrimShowing = true;
        }

        private void HidePassScrim()
        {
            if (passScrimSheet == null)
                return;

            passScrimSheet.gameObject.SetActive(false);
            IsPassScrimShowing = false;

            // After "I'm ready", yaw to the seat captured when the scrim opened
            // (Host 0° / Opponent 180°) — snap so Reduce Motion and cinematics cannot skip it.
            BoardCameraController.Active?.FacePlayerSeat(passScrimSeat, animate: false);
        }

        private void MaybeShowHotseatScrim(Player current, int turn)
        {
            bool hotseat = AiController.Instance == null || !AiController.Instance.IsAiEnabled;
            if (!hotseat || GameStateManager.Instance == null || GameStateManager.Instance.IsEndPhase())
            {
                lastHotseatTurnNumber = turn;
                return;
            }

            if (lastHotseatTurnNumber < 0 || turn < lastHotseatTurnNumber)
            {
                // First observation, or a new match / reset restarted the turn counter.
                lastHotseatTurnNumber = turn;
                return;
            }

            if (turn != lastHotseatTurnNumber)
            {
                lastHotseatTurnNumber = turn;
                ShowPassScrim(current);
            }
        }

        private void ApplyHudTypeScaleIfChanged()
        {
            bool larger = GameSession.LargerHudType;
            if (larger == lastAppliedLargerHudType)
                return;

            float scale = larger ? 1.25f : 1f;
            foreach (var entry in scalableTexts)
            {
                if (entry.text != null)
                    entry.text.fontSize = entry.baseSize * scale;
            }

            // Grow dock tap targets with Larger HUD so Menu/Pass labels stay usable.
            if (dockRow != null)
            {
                float width = larger ? 112f : 96f;
                float height = Mathf.Max(HudDesignSystem.DockHeight - 10f, HudDesignSystem.TouchMin) * (larger ? 1.1f : 1f);
                foreach (var layout in dockRow.GetComponentsInChildren<LayoutElement>(true))
                {
                    if (layout.transform.parent != dockRow)
                        continue;
                    layout.preferredWidth = width;
                    layout.minWidth = Mathf.Max(84f, width - 12f);
                    layout.preferredHeight = height;
                    layout.minHeight = height;
                }
            }

            lastAppliedLargerHudType = larger;
        }

        private void BuildEndScreen(RectTransform safe)
        {
            var end = HudBuilder.Stretch(safe, "EndScreen");
            HudBuilder.AddSlicedImage(end, null, HudDesignSystem.Scrim, raycast: true);

            var card = HudBuilder.CreateRect(
                end,
                "Card",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(480f, 320f));
            HudBuilder.AddSlicedImage(card, HudDesignSystem.PanelSprite, Color.white);

            var titleRt = HudBuilder.CreateRect(card, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 56f));
            titleRt.offsetMin = new Vector2(24f, -56f);
            titleRt.offsetMax = new Vector2(-24f, -8f);
            endTitle = HudBuilder.CreateText(titleRt, "Match complete", 28f, FontStyles.Bold, HudDesignSystem.Accent, TextAlignmentOptions.Top);
            RegisterScalableText(endTitle, 28f);

            var bodyRt = HudBuilder.CreateRect(card, "Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            // Leave room above for the title strip and below for Play again / Title.
            bodyRt.offsetMin = new Vector2(24f, 80f);
            bodyRt.offsetMax = new Vector2(-24f, -64f);
            endBody = HudBuilder.CreateText(bodyRt, "", 17f, FontStyles.Normal, HudDesignSystem.TextPrimary, TextAlignmentOptions.Top);
            RegisterScalableText(endBody, 17f);

            playAgainButton = HudBuilder.CreateDockButton(card, "Play again", true, () => GameResetService.ResetMatch());
            var againRt = playAgainButton.GetComponent<RectTransform>();
            againRt.anchorMin = new Vector2(0.5f, 0f);
            againRt.anchorMax = new Vector2(0.5f, 0f);
            againRt.pivot = new Vector2(0.5f, 0f);
            againRt.anchoredPosition = new Vector2(-108f, 16f);
            againRt.sizeDelta = new Vector2(196f, HudDesignSystem.TouchMin);

            titleButton = HudBuilder.CreateDockButton(card, "Title", false, () =>
            {
                GameResetService.ResetMatch();
                TitleMenu.Instance?.Show();
            });
            var titleButtonRt = titleButton.GetComponent<RectTransform>();
            titleButtonRt.anchorMin = new Vector2(0.5f, 0f);
            titleButtonRt.anchorMax = new Vector2(0.5f, 0f);
            titleButtonRt.pivot = new Vector2(0.5f, 0f);
            titleButtonRt.anchoredPosition = new Vector2(108f, 16f);
            titleButtonRt.sizeDelta = new Vector2(196f, HudDesignSystem.TouchMin);

            endScreenGroup = end.gameObject.AddComponent<CanvasGroup>();
            endScreenGroup.alpha = 0f;
            endScreenGroup.blocksRaycasts = false;
            end.gameObject.SetActive(false);
        }

        private void RefreshHud()
        {
            Player current = GameManager.Instance.GetCurrentPlayer();
            bool humanTurn = AiController.Instance == null || !AiController.Instance.IsAiPlayer(current);
            bool bonusPending = GameManager.Instance.PendingBonusMove;

            string phase = GameStateManager.Instance != null ? FriendlyPhase() : "Setup";
            bool houseExtras = MatchRules.HouseExtrasEnabled;
            string season = houseExtras && SeasonManager.Instance != null
                ? SeasonManager.Instance.GetCurrentSeason().ToString()
                : null;
            string holdNote = "";
            if (ReserveManager.Instance != null &&
                !ReserveManager.Instance.HasHoldReleased(current) &&
                ReserveManager.Instance.GetOnHoldCount(current) > 0)
            {
                // Count-only keeps the meta pill from spanning the board when several tiles sit on hold.
                holdNote = $" | Hold ×{ReserveManager.Instance.GetOnHoldCount(current)}";
            }

            string metaPrefix = season != null
                ? $"{phase} | {season} | Turn {GameManager.Instance.GetTurnNumber()}"
                : $"{phase} | Turn {GameManager.Instance.GetTurnNumber()}";
            metaLine.text = humanTurn
                ? $"{metaPrefix} · Your turn{holdNote}"
                : $"{metaPrefix} · Computer playing...{holdNote}";

            int hostScore = GameManager.Instance.GetLiveScore(Player.Host);
            int oppScore = GameManager.Instance.GetLiveScore(Player.Opponent);
            int hostHarmony = GameManager.Instance.CountHarmonizedPieces(Player.Host);
            int oppHarmony = GameManager.Instance.CountHarmonizedPieces(Player.Opponent);
            int hostMomentum = houseExtras && MomentumManager.Instance != null
                ? MomentumManager.Instance.GetMomentum(Player.Host) : 0;
            int oppMomentum = houseExtras && MomentumManager.Instance != null
                ? MomentumManager.Instance.GetMomentum(Player.Opponent) : 0;
            int hostEcho = houseExtras && EchoTileManager.Instance != null
                ? EchoTileManager.Instance.GetRevivalPoints(Player.Host) : 0;
            int oppEcho = houseExtras && EchoTileManager.Instance != null
                ? EchoTileManager.Instance.GetRevivalPoints(Player.Opponent) : 0;
            int hostRing = HarmonyRingDetector.GetRingProgress(Player.Host);
            int oppRing = HarmonyRingDetector.GetRingProgress(Player.Opponent);

            // You-first: your stats read full-size on top, opponent's are a quieter second line.
            // Colorblind Assist adds non-hue seat marks (filled circle vs diamond) — size alone is not enough.
            string youMark = GameSession.ColorblindAssist ? "● " : string.Empty;
            string oppMark = GameSession.ColorblindAssist ? "◆ " : string.Empty;
            if (houseExtras)
            {
                youLine.text =
                    $"{youMark}You  {hostScore} pts · Momentum {hostMomentum} · Harmony {hostHarmony} · " +
                    $"Ring {hostRing}/{HarmonyRingDetector.MinRingSize} · Echo {hostEcho}/10";
                oppLine.text =
                    $"{oppMark}Opponent  {oppScore} pts · Momentum {oppMomentum} · Harmony {oppHarmony} · " +
                    $"Ring {oppRing}/{HarmonyRingDetector.MinRingSize} · Echo {oppEcho}/10";
            }
            else
            {
                // Compact single-line copy so "Harmony … Ring" never wraps mid-phrase.
                youLine.text =
                    $"{youMark}You {hostScore} · H{hostHarmony} · Ring {hostRing}/{HarmonyRingDetector.MinRingSize}";
                oppLine.text =
                    $"{oppMark}Opponent {oppScore} · H{oppHarmony} · Ring {oppRing}/{HarmonyRingDetector.MinRingSize}";
            }

            GameCoach.Instance?.EvaluateHudState(current, humanTurn);
            MaybeShowHotseatScrim(current, GameManager.Instance.GetTurnNumber());

            NotifyRingThreat(Player.Host, hostRing);
            NotifyRingThreat(Player.Opponent, oppRing);

            contextLine.text = BuildContextMessage(current);

            bool canPass = humanTurn && !GameManager.Instance.HasLegalActions(current);
            int momentum = MomentumManager.Instance != null ? MomentumManager.Instance.GetMomentum(current) : 0;
            if (passButtonLabel != null)
                passButtonLabel.text = "Pass";
            passButton.Interactable = humanTurn && canPass;
            if (extraMoveButton != null)
            {
                extraMoveButton.Interactable = humanTurn && !bonusPending &&
                    GameManager.Instance.CanGrantExtraMove(current);
            }

            reviveButton.Interactable = humanTurn && !bonusPending && momentum > 0 &&
                GameInputController.GetMomentumTargets(current, MomentumSpendMode.Revive).Count > 0;
            freezeButton.Interactable = humanTurn && !bonusPending && momentum > 0 &&
                GameInputController.GetMomentumTargets(current, MomentumSpendMode.Freeze).Count > 0;
            rotateButton.Interactable = humanTurn && !bonusPending &&
                GameInputController.Instance?.SelectedBoardPiece != null &&
                GameInputController.Instance.SelectedBoardPiece.Type == PieceType.Wheel &&
                GameInputController.Instance.SelectedBoardPiece.Owner == current;

            guideSheet.gameObject.SetActive(showGuide);
            logSheet.gameObject.SetActive(showLog);

            if (showLog && GameLogManager.Instance != null)
            {
                var entries = GameLogManager.Instance.GetEntries();
                var builder = new StringBuilder();
                int start = Mathf.Max(0, entries.Count - 10);
                for (int i = start; i < entries.Count; i++)
                    builder.AppendLine(entries[i].ToString());
                logBody.text = builder.ToString();
            }

            int turn = GameManager.Instance.GetTurnNumber();
            if ((current != lastBannerPlayer || turn != lastBannerTurn) && turn > 1)
                UiAudio.Instance?.PlayNotify();
            lastBannerPlayer = current;
            lastBannerTurn = turn;
        }

        private void RefreshEchoChooser()
        {
            if (echoSheet == null || EchoTileManager.Instance == null)
                return;

            if (!MatchRules.HouseExtrasEnabled)
            {
                echoSheet.gameObject.SetActive(false);
                return;
            }

            bool show = EchoTileManager.Instance.HasPendingEchoChoice;
            echoSheet.gameObject.SetActive(show);
            if (!show)
            {
                lastEchoSignature = "";
                return;
            }

            var types = EchoTileManager.Instance.PendingEchoTypes;
            var signature = new StringBuilder();
            signature.Append(EchoTileManager.Instance.PendingEchoPlayer).Append(':');
            foreach (PieceType type in types)
                signature.Append(type).Append(',');

            string sig = signature.ToString();
            if (sig == lastEchoSignature)
                return;

            lastEchoSignature = sig;
            if (echoTitle != null)
                echoTitle.text = "Choose Echo flower";

            for (int i = echoButtonRow.childCount - 1; i >= 0; i--)
                Destroy(echoButtonRow.GetChild(i).gameObject);

            foreach (PieceType type in types)
            {
                PieceType chosen = type;
                HudBuilder.CreateDockButton(echoButtonRow, FriendlyEchoName(chosen), true, () =>
                {
                    EchoTileManager.Instance?.ConfirmPendingEcho(chosen);
                    lastEchoSignature = "";
                });
            }
        }

        private void NotifyRingThreat(Player player, int ringProgress)
        {
            int threat = HarmonyRingDetector.MinRingSize - 1;
            ref int last = ref (player == Player.Host ? ref lastHostRingThreat : ref lastOppRingThreat);
            if (ringProgress == threat && last != threat)
            {
                string who = player == Player.Host ? "You are" : "The computer is";
                GameplayFeedback.Show($"{who} one harmony from a winning ring!", 4.5f);
                UiAudio.Instance?.PlayNotify();
            }

            last = ringProgress;
        }

        private static string FriendlyEchoName(PieceType type) =>
            type switch
            {
                PieceType.Chrysanthemum => "Chrys",
                PieceType.Rhododendron => "Rhodo",
                _ => type.ToString()
            };

        private void RefreshToast()
        {
            if (toastGroup == null)
                return;

            if (!GameplayFeedback.TryGetMessage(out string message))
            {
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 5f);
                if (toastRect != null)
                    toastRect.anchoredPosition = toastRestPosition;
                return;
            }

            toastLine.text = message;
            toastGroup.alpha = GameplayFeedback.GetDisplayAlpha();
            if (toastBackground != null)
            {
                bool danger = GameplayFeedback.IsErrorActive;
                toastBackground.color = danger ? HudDesignSystem.ToastDanger : HudDesignSystem.ToastInfo;
                if (toastLine != null)
                    toastLine.color = danger ? HudDesignSystem.TextOnAccent : HudDesignSystem.TextPrimary;
            }

            if (toastRect == null)
                return;

            if (GameSession.ReduceMotion)
            {
                // Reduce motion: fade only, no slide or spring pop.
                toastRect.anchoredPosition = toastRestPosition;
                toastRect.localScale = Vector3.one;
                return;
            }

            // Toast is top-anchored: slide down slightly on appear.
            float slide = GameplayFeedback.GetSlideOffset();
            toastRect.anchoredPosition = toastRestPosition + new Vector2(0f, slide);
            toastRect.localScale = Vector3.one * GameplayFeedback.GetPopScale();
        }

        private void ShowEndScreen()
        {
            if (GameEndManager.Instance == null || endScreenGroup == null)
                return;

            // Clear stale forfeit-confirm / illegal-move toast above the results card.
            GameplayFeedback.Clear();
            forfeitArmedUntil = 0f;

            endScreenGroup.gameObject.SetActive(true);
            endScreenGroup.alpha = 1f;
            endScreenGroup.blocksRaycasts = true;

            Player? winner = GameEndManager.Instance.Winner;
            bool youWon = winner.HasValue && winner.Value == Player.Host;
            bool vsAi = AiController.Instance != null && AiController.Instance.IsAiEnabled;
            string reason = GameEndManager.Instance.WinReason ?? "";
            bool forfeited = reason.IndexOf("forfeit", StringComparison.OrdinalIgnoreCase) >= 0;

            endTitle.text = !winner.HasValue
                ? "A quiet draw"
                : youWon
                    ? "Victory!"
                    : vsAi
                        ? "Defeat"
                        : $"{FormatSeatName(winner.Value)} wins";

            string body;
            if (forfeited)
            {
                // Title already says who won — body is the forfeit note only (no second win line).
                string forfeiter = reason.StartsWith("Host", StringComparison.OrdinalIgnoreCase) ? "Host"
                    : reason.StartsWith("Opponent", StringComparison.OrdinalIgnoreCase) ? "Opponent"
                    : "A player";
                body = $"{forfeiter} forfeited the match.";
            }
            else if (!winner.HasValue)
            {
                body = "Neither garden closed a ring — the match ends in balance.";
            }
            else if (youWon)
            {
                body = string.IsNullOrWhiteSpace(reason) || reason == "Harmony Ring"
                    ? "You win this match."
                    : $"{reason}\n\nYou win this match.";
            }
            else if (vsAi)
            {
                body = string.IsNullOrWhiteSpace(reason) || reason == "Harmony Ring"
                    ? "The computer wins this match."
                    : $"{reason}\n\nThe computer wins this match.";
            }
            else
            {
                body = string.IsNullOrWhiteSpace(reason) || reason == "Harmony Ring"
                    ? $"{FormatSeatName(winner.Value)} wins this match."
                    : $"{reason}\n\n{FormatSeatName(winner.Value)} wins this match.";
            }

            // Keep the .tsv path out of the card — export still happens; toast if needed.
            GameLogManager.Instance?.EnsureMatchEndExport();

            endBody.text =
                $"{body}\n\n" +
                $"Host {GameEndManager.Instance.HostScore}  |  Opponent {GameEndManager.Instance.OpponentScore}";
        }

        private static string FormatSeatName(Player player) =>
            player == Player.Host ? "Host" : "Opponent";

        private void HideEndScreen()
        {
            if (endScreenGroup == null || !endScreenGroup.gameObject.activeSelf)
                return;

            endScreenGroup.gameObject.SetActive(false);
            endScreenGroup.blocksRaycasts = false;
        }

        private static string FriendlyPhase()
        {
            return GameStateManager.Instance.GetCurrentPhase() switch
            {
                // Portfolio core has no seasons calendar — "Opening" avoids implying a Spring season.
                GamePhase.Spring => MatchRules.HouseExtrasEnabled ? "Spring" : "Opening",
                GamePhase.Play => "Play",
                GamePhase.End => "End",
                _ => GameStateManager.Instance.GetCurrentPhase().ToString()
            };
        }

        private static string BuildContextMessage(Player current)
        {
            // Surface illegal-move / confirm reasons on the dock context, not only the toast.
            if (GameplayFeedback.TryGetMessage(out string feedback))
            {
                if (instance != null && instance.contextLine != null)
                {
                    instance.contextLine.color = GameplayFeedback.IsErrorActive
                        ? HudDesignSystem.Danger
                        : HudDesignSystem.TextSecondary;
                }

                return feedback;
            }

            if (instance != null && instance.contextLine != null)
                instance.contextLine.color = HudDesignSystem.TextSecondary;

            bool houseExtras = MatchRules.HouseExtrasEnabled;

            if (houseExtras && EchoTileManager.Instance != null && EchoTileManager.Instance.HasPendingEchoChoice)
                return "Choose which Ghost Echo flower to summon.";

            if (houseExtras && GameManager.Instance != null && GameManager.Instance.PendingBonusMove)
                return "Extra Move active — move a second tile.";

            if (GameStateManager.Instance != null && GameStateManager.Instance.IsSpringPhase())
            {
                PieceType? drawn = ReserveManager.Instance.GetSpringDrawnFlower(current);
                if (!drawn.HasValue)
                    return houseExtras ? "Drawing spring tile..." : "Drawing opening tile...";

                int remaining = GameManager.Instance.GetSpringPlacementsRemaining();
                int total = PieceRules.SpringFlowerCount;
                return $"Place {drawn.Value} on your side | {remaining} of {total} left.";
            }

            if (GameInputController.Instance?.SelectedBoardPiece != null)
            {
                var selected = GameInputController.Instance.SelectedBoardPiece;
                if (selected.Type == PieceType.Boat)
                {
                    return BoatManager.Instance != null && BoatManager.Instance.HasCargo(selected)
                        ? "Move the Boat with cargo, tap empty adjacent to unload, or press U."
                        : "Move the Boat, or tap an adjacent flower to load cargo.";
                }

                return selected.Type == PieceType.Wheel ? "Move the wheel or tap Rotate." : $"Move your {selected.Type}.";
            }

            if (BoardPieceDragController.Instance != null && BoardPieceDragController.Instance.IsDragging)
                return "Release on a blue marker.";

            if (HandTrayController.Instance != null && HandTrayController.Instance.IsTrayDragActive)
                return "Release to place from your rack.";

            if (houseExtras && GameInputController.Instance?.MomentumMode == MomentumSpendMode.Revive)
                return "Select a wilted tile to revive (costs 1 Momentum).";

            if (houseExtras && GameInputController.Instance?.MomentumMode == MomentumSpendMode.Freeze)
                return "Select a tile to Freeze wilt for a turn (costs 1 Momentum).";

            int hostRing = HarmonyRingDetector.GetRingProgress(Player.Host);
            int oppRing = HarmonyRingDetector.GetRingProgress(Player.Opponent);
            int threat = HarmonyRingDetector.MinRingSize - 1;
            if (hostRing >= threat)
                return hostRing >= HarmonyRingDetector.MinRingSize
                    ? "Ring complete — match ending."
                    : "One harmony from your winning ring!";
            if (oppRing >= threat)
                return "Computer is one harmony from a winning ring — disrupt it!";

            if (houseExtras)
            {
                int momentum = MomentumManager.Instance != null ? MomentumManager.Instance.GetMomentum(current) : 0;
                int echoPts = EchoTileManager.Instance != null ? EchoTileManager.Instance.GetRevivalPoints(current) : 0;
                if (momentum > 0)
                    return $"You have {momentum} Momentum — tap Extra Move for a second move, or Revive / Freeze.";
                if (echoPts > 0)
                    return $"Echo {echoPts}/10 — at 10 you choose a Ghost flower.";

                int wiltedCount = CountWiltedTiles(current);
                if (wiltedCount > 0)
                {
                    return wiltedCount == 1
                        ? "One of your tiles is wilting — Revive or Freeze it before it fades."
                        : $"{wiltedCount} of your tiles are wilting — Revive or Freeze them before they fade.";
                }
            }

            if (!GameManager.Instance.HasLegalActions(current))
                return "No moves left - Pass is ready.";

            if (AiController.Instance != null && AiController.Instance.IsAiPlayer(current))
                return "Waiting for the computer...";

            return "Tap a tile or drag from your rack.";
        }

        private static int CountWiltedTiles(Player player)
        {
            if (BoardManager.Instance == null)
                return 0;

            int count = 0;
            foreach (var piece in BoardManager.Instance.GetAllPieces())
            {
                if (piece != null && piece.Owner == player && piece.WiltLevel > 0)
                    count++;
            }

            return count;
        }
    }
}
