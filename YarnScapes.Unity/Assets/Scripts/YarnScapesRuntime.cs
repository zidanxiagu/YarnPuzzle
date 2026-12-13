using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;
using WeaveKit.Unity;

public sealed partial class YarnScapesRuntime : MonoBehaviour
{
    public string LaunchLevelId;
    public LocalProgressStore SharedProgress;
    public System.Action HomeRequested;
    public System.Action<string> LevelCompleted;
    private bool leaving;
    private static string requestedLevelId;
    private static readonly Color Ink = new Color32(52,68,60,255);

    private ResourcesLevelRepository levelRepository;
    private LocalProgressStore progressStore;
    private PixelBoardRenderer board;
    public RectTransform BoardRect => board != null ? board.Rect : null;
    private string approvedArtworkLease;
    private LevelDefinition level;
    private Image progressFill;
    private Text progressPercent;
    private int displayedStitches = -1;
    private GameObject[] paletteChecks;
    private Text feedbackText;
    private CanvasGroup feedbackGroup;
    private float feedbackUntil, feedbackFade;
    private const float FeedbackExitSeconds = .09f;
    private GameObject completionOverlay;
    private GameObject levelPickerOverlay;
    private Transform canvasRoot;
    private AudioSource audioSource;
    private BoardViewportInput viewportInput;
    private struct WorkingStrand
    {
        public YarnThreadGraphic Thread;
        public int ColorIndex;
        public float Phase;
        public System.Collections.Generic.List<int> Stitches;
    }
    private readonly WorkingStrand[] strands = new WorkingStrand[PixelBoardRenderer.MaxConcurrentRoutes];
    private int lastStitch = -1;
    private bool completing;
    private CompletionSequence settlement;
    private readonly System.Collections.Generic.List<Sprite> ownedSprites = new System.Collections.Generic.List<Sprite>();
    private Button[] paletteButtons;
    private WoundSpoolGraphic[] reels;
    private int[] reelCapacities;
    private Text[] paletteLabels;
    private ScrollRect paletteScroll;
    private WeavingAudio weavingAudio;
    private CompletionFeedback colorFeedback;
    private bool systemReducedMotion;
    private bool ReduceMotion => systemReducedMotion || progressStore.Settings.reduceMotion;
    public static bool AcceptanceMode => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--acceptance-output") >= 0;

    public static void RequestLevel(string levelId)
    {
        requestedLevelId = NormalizeLevelId(levelId);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void Start()
    {
        EnsureDisplayCamera();
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.Portrait;
        var target = NormalizeLevelId(LaunchLevelId) ?? requestedLevelId ?? CommandLineLevelId();
        if (target == null && !AcceptanceMode)
        {
            gameObject.AddComponent<YarnScapesApp>();
            enabled = false;
            return;
        }
        levelRepository = new ResourcesLevelRepository();
        progressStore = SharedProgress ?? new LocalProgressStore();
        level = levelRepository.Load(target);
        if (level == null)
        {
            var entries = levelRepository.LoadCatalog();
            if (entries.Length > 0) level = levelRepository.Load(entries[0].levelId);
        }
        if (level == null)
        {
            return;
        }

        BuildInterface();
        if (HomeRequested==null)
        {
            standaloneTransitions=WarmTransitions.Create(transform);
            standaloneTransitions.Reveal();
        }
    }

    // Overlay UI draws without a camera, but the Game view warns unless Display 1 has one.
    private static void EnsureDisplayCamera()
    {
        foreach (var existing in Camera.allCameras)
        {
            if (existing != null && existing.targetTexture == null && existing.targetDisplay == 0) return;
        }

        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = WarmUI.Paper;
        camera.orthographic = true;
        camera.cullingMask = 0;
        camera.depth = -100;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        if (UnityEngine.Object.FindObjectOfType<AudioListener>() == null) cameraObject.AddComponent<AudioListener>();
    }

    private static string CommandLineLevelId()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length; i++)
        {
            const string prefix = "--level-id=";
            if (args[i].StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeLevelId(args[i].Substring(prefix.Length));
            }
            if (string.Equals(args[i], "--level-id", System.StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return NormalizeLevelId(args[i + 1]);
            }
        }
        return null;
    }

    private static string NormalizeLevelId(string value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        return value.StartsWith("level_", System.StringComparison.OrdinalIgnoreCase) ? value : "level_" + value;
    }

    private void BuildInterface()
    {
        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        CreateWeaveShell();
        var boardViewport = boardWindow;
        var boardObject = new GameObject("PixelBoard", typeof(RectTransform), typeof(PixelBoardRenderer));
        boardObject.transform.SetParent(boardViewport.transform, false);
        board = boardObject.GetComponent<PixelBoardRenderer>();
        var yarnTexture = Resources.Load<Texture2D>("Textures/yarn_piece");
        var yarnSprite = CreateSprite(yarnTexture);
        var artTexture = LevelArtwork.Acquire(level.levelId);
        if (artTexture != null) approvedArtworkLease = level.levelId;
        else artTexture = Resources.Load<Texture2D>(level.artImageResource);
        var view = YarnScapesComposition.BoardSettings(level, yarnSprite, artTexture);
        view.LayeredStitchGuide = view.KnitStitches;
        if (view.LayeredStitchGuide)
        {
            view.SelectedNumberColor = Color.white;
            view.NumberColor = new Color32(52, 52, 52, 170);
        }
        board.Build(YarnScapesComposition.Grid(level), view, HandleCellClicked);
        if (board.UsesArtworkReveal)
            B2GameShadow.Add(board.Rect, board.ArtworkView.Artwork, board.Rect.rect.width * 5 / 362);
        viewportInput = boardViewport.gameObject.AddComponent<BoardViewportInput>();
        viewportSettings = new ViewportSettings { Padding = 0, SnapFitToLogicalPixels = board.UsesArtworkReveal };
        if (board.UsesArtworkReveal) viewportSettings.FitFraction = PatternFitFraction(level);
        else viewportSettings.NumberZoom = 1f;
        viewportInput.Initialize(board, viewportSettings);
        var saved = progressStore.Get(level.levelId);
        if (!AcceptanceMode && saved != null && saved.filledIndices != null)
        {
            board.RestoreProgress(saved.filledIndices, true);
        }

        colorFeedback = gameObject.AddComponent<CompletionFeedback>();
        systemReducedMotion = CompletionFeedback.SystemReducedMotion;
        CreatePaletteStrip();
        paletteButtons = new Button[level.palette.Length];
        reels = new WoundSpoolGraphic[level.palette.Length];
        reelCapacities = new int[level.palette.Length];
        foreach (int color in level.cells)
            if (color >= 0) reelCapacities[color]++;
        paletteChecks = new GameObject[level.palette.Length];
        paletteLabels = new Text[level.palette.Length];
        for (var i = 0; i < level.palette.Length; i++)
        {
            CreatePaletteButton(paletteScroll.content, i);
            reels[i].ReduceMotion = ReduceMotion;
        }
        // Resume the player's choice, including the pause between two colors.
        int initialColor = AcceptanceMode ? 0 : saved?.selectedColor ?? 0;
        if (board.FilledCount == 0 && board.Remaining(initialColor) == 0)
            initialColor = System.Array.FindIndex(reelCapacities, count => count > 0);
        if (board.Remaining(initialColor) > 0) board.SelectColor(initialColor);

        LayoutWeave();
        var sparkleSprite = CreateSprite(Resources.Load<Texture2D>("Textures/pixel_sparkle_tintable"));
        var threadTexture = Resources.Load<Texture2D>(board.UsesArtworkReveal ? "WeaveKit/Wool/WorkingYarn" : "WeaveKit/thread_strip");
        var threadStyle = new ThreadStyle { SourceExitOffset = new Vector2(33,44), Width = 2.8f, ShadowWidth = 3.4f, ShadowOffset = .9f, TextureRepeatLength = 66, TipSize = 13 };
        for (int slot = 0; slot < strands.Length; slot++)
        {
            var threadObject = new GameObject(slot == 0 ? "YarnThread" : "YarnThread_" + (slot + 1), typeof(RectTransform), typeof(YarnThreadGraphic));
            threadObject.transform.SetParent(canvasRoot, false);
            threadObject.transform.SetSiblingIndex(palettePanel.GetSiblingIndex() + 1 + slot);
            Stretch(threadObject.GetComponent<RectTransform>());
            var thread = threadObject.GetComponent<YarnThreadGraphic>();
            thread.SourceViewport = paletteScroll.viewport;
            if (board.UsesArtworkReveal) thread.InitializeKnitting(board, boardViewport.rectTransform, threadTexture, threadStyle);
            else thread.Initialize(board, sparkleSprite, threadTexture, threadStyle);
            strands[slot] = new WorkingStrand { Thread = thread, ColorIndex = -1,
                Stitches = new System.Collections.Generic.List<int>(64) };
        }
        board.RouteStarted += BeginRoute;
        board.RouteStitchProgressed += DrawStitch;
        board.RouteStitchReached += CommitStitch;
        board.RouteEnded += EndRoute;
        board.RouteCancelled += CancelRoute;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        var music = Resources.Load<AudioClip>("Audio/background_music");
        if (music != null)
        {
            audioSource.clip = music;
            audioSource.volume = MusicVolume(0);
            if (progressStore.Settings.musicEnabled) audioSource.Play();
        }
        var motionAudio = new GameObject("WeavingSound");
        motionAudio.transform.SetParent(transform, false);
        weavingAudio = motionAudio.AddComponent<WeavingAudio>();
        weavingAudio.Initialize(progressStore.Settings);
        UpdateProgressBar();
        RefreshPalette();
        if (!AcceptanceMode && board.FilledCount==board.TotalCount)
        {
            var app=GetComponentInParent<YarnScapesApp>();
            if (app) app.ShowComplete(level.levelId);
            else PresentStandaloneCompletion(false);
        }
    }

    public void LeaveLevel() => SaveAndLeave(HomeRequested);

    private void SaveAndLeave(System.Action leave)
    {
        if (leaving || board == null || !SaveForTransition(() => SaveAndLeave(leave))) return;
        leaving = true;
        HideWeaveFeedback();
        viewportInput.enabled = false;
        board.CancelFills();
        StopSounds();
        StopAllCoroutines();
        viewportInput.CancelReturnToFit();
        leave?.Invoke();
    }

    private bool SaveForTransition(System.Action retry)
    {
        SaveCurrentProgress();
        if (AcceptanceMode || progressStore.LastError == null) return true;
        CloseGameOverlay();
        viewportInput.enabled = false;
        levelPickerOverlay = ArtworkDialog.Show((RectTransform)canvasRoot, "SaveError", "Couldn't save progress",
            "Your stitches are still here. Try saving again.", "StayHere", "Stay here", CloseGameOverlay,
            "RetrySave", "Try again", () => { CloseGameOverlay(); retry(); });
        return false;
    }

    private void SaveCurrentProgress()
    {
        if (!AcceptanceMode && board != null && level != null && progressStore != null)
            progressStore.SaveLevel(level, board.FilledCount, board.FilledCount == board.TotalCount,
                board.GetFilledIndices(), board.SelectedColor);
    }
    private void OnApplicationPause(bool paused)
    {
        if (weavingAudio) weavingAudio.SetPaused(paused);
        if (paused) { if (!leaving) SaveCurrentProgress(); }
        else if (weavingAudio && board && board.IsFilling && !leaving) weavingAudio.Begin();
    }
    private void OnApplicationFocus(bool focused)
    {
        if (!focused && !Application.isMobilePlatform && !leaving) SaveCurrentProgress();
    }
    private void OnDisable()
    {
        SaveInterruptedProgress();
        StopSounds();
    }

    private void SaveInterruptedProgress()
    {
        if (leaving || board == null || level == null || progressStore == null || AcceptanceMode) return;
        var storedCount = progressStore.Get(level.levelId)?.filledCells ?? 0;
        if (board.FilledCount != storedCount || progressStore.LastError != null) SaveCurrentProgress();
    }

    private void StopSounds()
    {
        if (weavingAudio != null) weavingAudio.Stop();
    }
    private void OnApplicationQuit() { if (!leaving) SaveCurrentProgress(); }
    private void CloseGameOverlay()
    {
        if (levelPickerOverlay != null)
        {
            WarmOverlayFade.Dismiss(levelPickerOverlay);
            levelPickerOverlay = null;
        }
        viewportInput.enabled = completionOverlay == null;
    }

    private void ShowGameSettings()
    {
        if (levelPickerOverlay != null) return;
        viewportInput.enabled = false;
        var page = CreateOverlay("GameSettingsOverlay");
        levelPickerOverlay = page.gameObject;
        var options = new[] {
            new WarmSettingsPage.Option("GameMusic","Music",() => progressStore.Settings.musicEnabled,() =>
            {
                progressStore.Settings.musicEnabled = !progressStore.Settings.musicEnabled;
                if (audioSource) { if (progressStore.Settings.musicEnabled) audioSource.Play(); else audioSource.Stop(); }
                progressStore.SaveSettings();
            }),
            new WarmSettingsPage.Option("GameSound","Weaving sounds",() => progressStore.Settings.soundEnabled,() =>
            {
                progressStore.Settings.soundEnabled = !progressStore.Settings.soundEnabled;
                if (!progressStore.Settings.soundEnabled) StopSounds();
                else if (board.IsFilling) weavingAudio.Begin();
                progressStore.SaveSettings();
            }),
            new WarmSettingsPage.Option("GameHaptics","Haptic feedback",()=>!progressStore.Settings.hapticsDisabled,()=>
            {
                progressStore.Settings.hapticsDisabled=!progressStore.Settings.hapticsDisabled;
                progressStore.SaveSettings();
            }),
            new WarmSettingsPage.Option("GameReduceMotion","Reduce motion",()=>progressStore.Settings.reduceMotion,()=>
            {
                progressStore.Settings.reduceMotion=!progressStore.Settings.reduceMotion;
                foreach (var reel in reels) reel.ReduceMotion = ReduceMotion;
                progressStore.SaveSettings();
            })
        };
        WarmSettingsPage.Build(page,logicalViewport.rect.size,CloseGameOverlay,"GameSettingsBack",options,
            progressStore.LastError,"Weaving",()=>progressStore.LastError,FindStitch,viewportInput.Fit);
    }

    private void ShowLevelPicker()
    {
        if (levelPickerOverlay != null) return;

        viewportInput.enabled = false;
        var overlay = CreateOverlay("LevelPickerOverlay");
        levelPickerOverlay = overlay.gameObject;
        float width = overlay.rect.width;
        float inset = WarmUI.Padding(logicalViewport.rect.width);
        var top = WarmUI.Mast(overlay,logicalViewport.rect.width,logicalViewport.rect.height,null,CloseGameOverlay,
            "CloseLevelPicker","Weaving");
        top += 4;
        top += WarmUI.Title(overlay,"Choose a piece",logicalViewport.rect.width,inset,top,width-2*inset)+12;
        var clip = WarmUI.Box(overlay,"LevelPickerViewport",inset,top,width-2*inset,Mathf.Max(1,overlay.rect.height-top-12));
        clip.gameObject.AddComponent<Image>().color = Color.white;
        clip.gameObject.AddComponent<RectMask2D>();
        var entries = levelRepository.LoadCatalog();
        var content = WarmUI.Box(clip,"LevelPickerContent",0,0,clip.rect.width,entries.Length*50);
        var scroll = clip.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = clip;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        for (var i=0; i<entries.Length; i++)
        {
            var entry=entries[i];
            var id=entry.levelId;
            var label=YarnScapesApp.FriendlyTitle(id,entry.displayName);
            WarmUI.Button(content,"Level_"+id,label,0,i*50,clip.rect.width,() => SaveAndLeave(() => standaloneTransitions.Navigate(()=>RequestLevel(id))));
        }
    }

    // Match the +3 dB output gain baked into the five effects in BakeWeavingAudio.py.
    private static readonly float MusicOutputGain = Mathf.Pow(10f, 3f / 20f);

    // Measured at the centre of each 3 s phrase of background_music.
    // Trim towards -43 LUFS before output gain. The original MP3
    // and its dynamics within each phrase stay intact.
    private static readonly float[] MusicLevels = {
        .151f, .164f, .165f, .149f, .151f, .153f, .161f, .155f, .139f, .139f,
        .130f, .136f, .146f, .153f, .149f, .126f, .124f, .146f, .141f, .136f,
        .123f, .122f, .140f, .128f, .128f, .119f, .156f, .145f, .152f, .170f, .151f
    };

    private static float MusicVolume(float seconds)
    {
        float position = Mathf.Clamp(seconds / 3f - .5f, 0, MusicLevels.Length - 1);
        int i = (int)position;
        return MusicOutputGain * Mathf.Lerp(MusicLevels[i], MusicLevels[Mathf.Min(i + 1, MusicLevels.Length - 1)], position - i);
    }

    private void Update()
    {
        if (board != null && (lastScreen.x != Screen.width || lastScreen.y != Screen.height || lastSafe != Screen.safeArea))
            LayoutWeave();
        if (board != null && board.IsFilling) UpdateProgressBar();
        UpdateWeaveFeedback();
        if (settlement)
        {
            if (HomeRequested==null && Input.GetKeyDown(KeyCode.Escape)) settlement.Skip();
            return;
        }
        // During settlement only FadeMusicForCompletion owns the volume.
        if (audioSource && audioSource.isPlaying) audioSource.volume = MusicVolume(audioSource.time);
        if (Input.GetKeyDown(KeyCode.Escape) && HomeRequested != null)
        {
            if (levelPickerOverlay != null) CloseGameOverlay();
            else LeaveLevel();
        }
    }

    private void SelectColor(int index)
    {
        // TryFill reserves its route immediately, one frame before BeginRoute.
        if (board.IsFilling || board.Remaining(index) == 0 || completing || leaving) return;
        if (board.SelectedColor != index)
        {
            // The previous yarn may still be fading after its last stitch.
            foreach (var strand in strands) strand.Thread.Clear();
            board.SelectColor(index);
            RefreshPalette();
        }
        EnsureSelectedSpoolVisible();
        HideWeaveFeedback();
        weavingAudio.SelectSpool();
    }

    private void RefreshPalette()
    {
        bool weaving = board.IsFilling;
        for (var i = 0; i < paletteButtons.Length; i++)
        {
            bool active = i == board.SelectedColor;
            paletteChecks[i].SetActive(active);
            numberMarks[i].gameObject.SetActive(active);
            var numeral = (B2Label)paletteLabels[i];
            numeral.Weight = active ? 700 : 500;
            numeral.font = WarmLibraryFonts.PageRubik(numeral.Weight);
            paletteLabels[i].color = active ? new Color32(172,68,7,255) : new Color32(53,72,58,255);
            var visual = (RectTransform)reels[i].transform.parent;
            visual.sizeDelta = active ? new Vector2(33,52) : new Vector2(31,49);
            visual.anchoredPosition = new Vector2(0, active ? -.5f : -1f);
            paletteButtons[i].interactable = board.Remaining(i) > 0 && (!weaving || active);
        }
    }

    private void EnsureSelectedSpoolVisible()
    {
        if (board.SelectedColor < 0) return;
        Canvas.ForceUpdateCanvases();
        var rect = paletteButtons[board.SelectedColor].GetComponent<RectTransform>();
        var left = rect.anchoredPosition.x - rect.rect.width * rect.pivot.x + paletteScroll.content.anchoredPosition.x;
        var right = left + rect.rect.width;
        var shift = left < 8 ? 8 - left : right > paletteScroll.viewport.rect.width - 8 ? paletteScroll.viewport.rect.width - 8 - right : 0;
        var position = paletteScroll.content.anchoredPosition;
        position.x = Mathf.Clamp(position.x + shift, Mathf.Min(0, paletteScroll.viewport.rect.width - paletteScroll.content.rect.width), 0);
        paletteScroll.content.anchoredPosition = position;
        paletteScroll.StopMovement();
    }

    private void HandleCellClicked(int index)
    {
        if (board.SelectedColor < 0)
        {
            if (!completing) ShowWeaveFeedback("Choose a spool first");
            return;
        }
        if (board.TryFill(index, board.SelectedColor))
        {
            if (board.ActiveRouteCount == 1) RefreshPalette();
            HideWeaveFeedback();
            return;
        }
        if (board.IsReserved(index)) ShowWeaveFeedback("This region is already weaving");
        else if (board.ActiveRouteCount >= strands.Length) ShowWeaveFeedback("All threads are weaving");
        else
        {
            ShowWeaveFeedback("Choose the matching color");
            weavingAudio.WrongArea();
        }
    }

    private void ShowWeaveFeedback(string message)
    {
        if (feedbackText == null)
        {
            var card = FrameworkUI.Panel(viewportInput.transform, "WeaveFeedback", Color.white);
            card.sprite = FrameworkUI.Rounded;
            card.type = Image.Type.Sliced;
            card.raycastTarget = false;
            feedbackGroup = card.gameObject.AddComponent<CanvasGroup>();
            feedbackGroup.blocksRaycasts = false;
            feedbackGroup.interactable = false;
            feedbackGroup.alpha = 0;
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = card.rectTransform.pivot = new Vector2(.5f, 0);
            card.rectTransform.anchoredPosition = new Vector2(0, 9);
            feedbackText = WarmUI.Label(card.rectTransform, "FeedbackMessage", "", 0, 0, 1, 32,
                14, Ink, weight: 500, align: TextAnchor.MiddleCenter);
        }
        var rect = (RectTransform)feedbackText.transform.parent;
        rect.gameObject.SetActive(true);
        feedbackText.text = message;
        var labelScale = feedbackText.rectTransform.localScale.x;
        var width = Mathf.Min(feedbackText.preferredWidth * labelScale + 18, ((RectTransform)viewportInput.transform).rect.width - 12);
        rect.sizeDelta = new Vector2(width, 32);
        feedbackText.rectTransform.sizeDelta = rect.sizeDelta / labelScale;
        feedbackUntil = Time.unscaledTime + 2f - FeedbackExitSeconds;
    }

    private void HideWeaveFeedback()
    {
        feedbackUntil = 0;
    }

    private void UpdateWeaveFeedback()
    {
        if (!feedbackGroup || !feedbackGroup.gameObject.activeSelf) return;
        bool visible = Time.unscaledTime < feedbackUntil;
        float duration = visible ? .13f : FeedbackExitSeconds;
        feedbackFade = Mathf.MoveTowards(feedbackFade, visible ? 1 : 0, Time.unscaledDeltaTime / duration);
        feedbackGroup.alpha = Mathf.SmoothStep(0, 1, feedbackFade);
        if (!visible && feedbackFade <= 0) feedbackGroup.gameObject.SetActive(false);
    }

    private void BeginRoute(int slot, int color, int seed)
    {
        strands[slot].Stitches.Clear();
        strands[slot].ColorIndex = color;
        strands[slot].Phase = 0;
        strands[slot].Thread.Begin(reels[color].Outlet, seed, board.GetColor(color));
        weavingAudio.Begin();
    }

    private void DrawStitch(int slot, int cell, float phase)
    {
        strands[slot].Thread.SetStitchPhase(cell, phase);
        weavingAudio.Pull(slot, phase);
        strands[slot].Phase = phase;
        UpdateReel(strands[slot].ColorIndex);
    }

    private void CommitStitch(int slot, int cell)
    {
        lastStitch = cell;
        strands[slot].Stitches.Add(cell);
        weavingAudio.ReleasePull(slot);
        if (!board.UsesArtworkReveal) strands[slot].Thread.Reach(cell);
        strands[slot].Phase = 0;
        UpdateReel(strands[slot].ColorIndex);
        UpdateProgressBar();
    }

    // All needles on the same spool draw from its one supply, including partial pulls.
    private void UpdateReel(int color)
    {
        float remaining = board.Remaining(color);
        foreach (var strand in strands)
            if (strand.ColorIndex == color) remaining -= strand.Phase;
        reels[color].SetSupply(remaining, reelCapacities[color]);
    }

    private void CancelRoute(int slot, int color)
    {
        if (strands[slot].Thread != null) strands[slot].Thread.Clear();
        if (weavingAudio) weavingAudio.ReleasePull(slot);
        strands[slot].ColorIndex = -1;
        if (board != null && reels[color] != null) UpdateReel(color);
        if (board == null || !board.IsFilling)
        {
            if (weavingAudio != null) weavingAudio.Stop();
            if (!leaving && board && isActiveAndEnabled) RefreshPalette();
            SaveInterruptedProgress();
        }
    }

    private void EndRoute(int slot, int color)
    {
        strands[slot].Thread.End();
        strands[slot].ColorIndex = -1;
        UpdateReel(color);
        if (!board.IsFilling) weavingAudio.End();
        if (strands[slot].Stitches.Count > 0)
        {
            if (board.UsesArtworkReveal)
                board.ArtworkView.FinishRegion(strands[slot].Stitches, ReduceMotion);
            weavingAudio.RegionFinished();
        }
        if (board.SelectedColor == color && board.Remaining(color) == 0)
        {
            colorFeedback.ColorCompleted(progressStore.Settings);
            board.ClearSelection();
        }
        RefreshPalette();
        SaveCurrentProgress();
        if (board.FilledCount == board.TotalCount && !board.IsFilling && !completing)
        {
            completing = true;
            StartCoroutine(CompleteRoutine());
        }
    }

    private IEnumerator CompleteRoutine()
    {
        if (viewportInput.Zoom>1.001f || viewportInput.Pan.sqrMagnitude>.01f)
            yield return viewportInput.ReturnToFit(level.completionDelaySeconds);
        // At fit there is no camera transition to keep the last region visible.
        if (board.UsesArtworkReveal)
            while (board.ArtworkView.IsFinishingRegion) yield return null;
        FinishLevel();
    }

    private void FinishLevel()
    {
        if (leaving || settlement) return;
        // EndRoute commits the last stitch before the optional return from manual zoom.
        var stored=progressStore.Get(level.levelId);
        bool saved=stored!=null && stored.completed && stored.filledCells==board.TotalCount && progressStore.LastError==null;
        if (!saved && !SaveForTransition(FinishLevel)) return;
        HideWeaveFeedback();
        // The pull has already stopped. Let the last glint decay naturally,
        // including when reduced motion shortens the visual finish.
        if (LevelCompleted != null) { LevelCompleted(level.levelId); return; }
        PresentStandaloneCompletion(true);
    }

    internal void PresentCompletion(string resource,bool animate,System.Action next,System.Action collection)
    {
        if (settlement) return;
        if (levelPickerOverlay) CloseGameOverlay();
        if (audioSource && audioSource.isPlaying) StartCoroutine(FadeMusicForCompletion());
        viewportInput.enabled=false;
        var boardVisibility=boardWindow.gameObject.AddComponent<CanvasGroup>();
        boardVisibility.alpha=0;
        boardVisibility.blocksRaycasts=boardVisibility.interactable=false;
        foreach(var parent in new[] {chromeLayer,palettePanel})
        {
            var controls=parent.gameObject.AddComponent<CanvasGroup>();
            controls.blocksRaycasts=controls.interactable=false;
        }
        var oldGear=chromeLayer.Find("WeaveMast/GameSettings");
        if (oldGear) oldGear.gameObject.SetActive(false);
        foreach (var strand in strands) if (strand.Thread) strand.Thread.gameObject.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        var overlay=WarmUI.Box((RectTransform)canvasRoot,"CompletionOverlay",0,0,0,0);
        Stretch(overlay);
        completionOverlay=overlay.gameObject;
        settlement=overlay.gameObject.AddComponent<CompletionSequence>();
        Vector2? focus=lastStitch<0 ? (Vector2?)null :
            new Vector2((lastStitch%level.width+.5f)/level.width,(lastStitch/level.width+.5f)/level.height);
        settlement.Begin(boardWindow.rectTransform,YarnScapesApp.FriendlyTitle(level.levelId,level.displayName),
            resource,focus,progressStore.Settings,animate,next,collection,
            colorFeedback.TouchRequests > 0);
    }

    private IEnumerator FadeMusicForCompletion()
    {
        float initial=audioSource.volume;
        for(float time=0;time<.12f;time+=Time.unscaledDeltaTime)
        {
            audioSource.volume=initial*(1-Mathf.SmoothStep(0,1,time/.12f));
            yield return null;
        }
        audioSource.Stop();
    }

    internal bool TrySkipCompletion()
    {
        if (!settlement || !settlement.IsPlaying) return false;
        settlement.Skip();
        return true;
    }

    private void PresentStandaloneCompletion(bool animate)
    {
        var entries=levelRepository.LoadCatalog();
        int current=System.Array.FindIndex(entries,item=>item.levelId==level.levelId);
        string source=current>=0 ? entries[current].sourceResource : level.artImageResource;
        string next=null;
        for(int i=1;current>=0 && i<entries.Length;i++)
        {
            var candidate=entries[(current+i)%entries.Length].levelId;
            if (progressStore.Get(candidate)?.completed==true) continue;
            next=candidate;
            break;
        }
        System.Action openNext=null;
        if(next!=null) openNext=()=>standaloneTransitions.Navigate(()=>RequestLevel(next));
        PresentCompletion(source,animate,openNext,()=>standaloneTransitions.Navigate(()=>
        {
            var app=new GameObject("YarnScapes").AddComponent<YarnScapesApp>();
            app.OpenCollectionOnStart=true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }));
    }

    private void UpdateProgressBar()
    {
        if (!progressFill || board == null || board.FilledCount == displayedStitches) return;
        displayedStitches = board.FilledCount;
        float fraction = (float)displayedStitches / Mathf.Max(1,board.TotalCount);
        int percent = displayedStitches == 0 ? 0 : displayedStitches == board.TotalCount ? 100 :
            Mathf.Clamp(Mathf.RoundToInt(100f * fraction), 1, 99);
        progressPercent.text = percent + "%";
        var track = (RectTransform)progressFill.rectTransform.parent;
        progressFill.enabled = displayedStitches > 0;
        progressFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, track.rect.width * fraction);
    }

    private Sprite CreateSprite(Texture2D texture)
    {
        if (texture == null)
        {
            return null;
        }
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        ownedSprites.Add(sprite);
        return sprite;
    }

    private void OnDestroy()
    {
        LevelArtwork.Release(approvedArtworkLease);
        foreach (var sprite in ownedSprites) if (sprite != null) Destroy(sprite);
        ownedSprites.Clear();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

}
