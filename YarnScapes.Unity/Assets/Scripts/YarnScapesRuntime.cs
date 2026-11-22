using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;
using WeaveKit.Unity;

public sealed class YarnScapesRuntime : MonoBehaviour
{
    public string LaunchLevelId;
    public LocalProgressStore SharedProgress;
    public System.Action HomeRequested;
    public System.Action<string> LevelCompleted;
    private bool leaving;
    private const string FirstLevelId = "level_326863";
    private static string requestedLevelId;
    private static readonly Color PageBackground = YarnTheme.Sky;
    private static readonly Color PanelBackground = YarnTheme.Paper;
    private static readonly Color Ink = YarnTheme.Ink;
    private static readonly Color MutedInk = YarnTheme.Muted;

    private ResourcesLevelRepository levelRepository;
    private LocalProgressStore progressStore;
    private PixelBoardRenderer board;
    private string approvedArtworkLease;
    private LevelDefinition level;
    private Text progressText;
    private Image progressFill;
    private GameObject[] paletteChecks;
    private Text statusText;
    private Text selectedColorText;
    private Text titleText;
    private GameObject completionOverlay;
    private GameObject levelPickerOverlay;
    private Transform canvasRoot;
    private int selectedColor;
    private AudioSource audioSource;
    private Font rubikRegular;
    private Font rubikMedium;
    private Font rubikBold;
    private BoardViewportInput viewportInput;
    private YarnThreadGraphic thread;
    private CompletionBurst completionBurst;
    private readonly System.Collections.Generic.List<Sprite> ownedSprites = new System.Collections.Generic.List<Sprite>();
    private Button[] paletteButtons;
    private RectTransform[] paletteOutlets;
    private Text[] paletteLabels;
    private ScrollRect paletteScroll;
    private AudioSource effectsSource;
    private WeavingAudio weavingAudio;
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
        level = levelRepository.Load(target ?? FirstLevelId);
        if (level == null)
        {
            level = levelRepository.Load("level_0001");
        }
        if (level == null)
        {
            return;
        }

        rubikRegular = rubikMedium = YarnTheme.Body;
        rubikBold = YarnTheme.Bold;
        BuildInterface();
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
        camera.backgroundColor = FrameworkUI.Paper;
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
        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(941f, 1672f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (FindObjectOfType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        var backdrop = CreatePanel(canvasObject.transform, "WindowBackground", PageBackground);
        Stretch(backdrop.rectTransform);UIArtV2.Backdrop(backdrop,"gameplay");
        var frame = new GameObject("PortraitFrame", typeof(RectTransform));
        frame.transform.SetParent(canvasObject.transform, false);
        var frameRect = frame.GetComponent<RectTransform>();
        frameRect.anchorMin = frameRect.anchorMax = new Vector2(.5f, .5f);
        frameRect.sizeDelta = new Vector2(941, UIArtV2.DesignHeight);
        frame.AddComponent<ReferenceArtboard>().Fit();
        var extraHeight=UIArtV2.DesignHeight-1672;
        canvasRoot = frame.transform;

        var background = CreatePanel(canvasRoot, "Background", PageBackground);
        Stretch(background.rectTransform);
        UIArtV2.Backdrop(background,"gameplay");


        var back = ReferenceUI.Button(canvasRoot,"gameplay","back",HomeRequested!=null?"BackHome":"LevelPicker",()=>{if(HomeRequested!=null)LeaveLevel();else ShowLevelPicker();});
        ReferenceUI.Icon(back.transform,"gameplay","back-icon",YarnIconKind.Back);
        ReferenceUI.Place(back.GetComponent<RectTransform>(),"gameplay","back");
        titleText = CreateText(canvasRoot, YarnScapesApp.FriendlyTitle(level.levelId,level.displayName), 66, TextAnchor.MiddleCenter, Ink, rubikBold);
        ReferenceUI.Place(titleText.rectTransform,"gameplay","heading");
        ReferenceUI.Typography(titleText,"gameplay","heading");
        var settingsButton=ReferenceUI.Button(canvasRoot,"gameplay","settings","GameSettings",ShowGameSettings);
        ReferenceUI.Icon(settingsButton.transform,"gameplay","settings-icon",YarnIconKind.Gear);
        ReferenceUI.Place(settingsButton.GetComponent<RectTransform>(),"gameplay","settings");
        progressFill=FrameworkUI.ProgressBar(canvasRoot,"GameProgress",0,.06f,.885f,.73f,.019f);
        ReferenceUI.Place(progressFill.transform.parent.GetComponent<RectTransform>(),"gameplay","progress");
        progressText=CreateText(canvasRoot,"0%",47,TextAnchor.MiddleCenter,Ink,rubikBold);
        ReferenceUI.Place(progressText.rectTransform,"gameplay","percent");ReferenceUI.Typography(progressText,"gameplay","percent");
        var boardPanel=FrameworkUI.Card(canvasRoot,"BoardPanel",.045f,.365f,.91f,.50f);
        ReferenceUI.Place(boardPanel.rectTransform,"gameplay","board-mat",0,extraHeight);
        var boardViewport=FrameworkUI.Panel(boardPanel.transform,"BoardViewport",Color.clear);
        ReferenceUI.Place(boardViewport.rectTransform,"gameplay","board");boardViewport.gameObject.AddComponent<RectMask2D>();
        var boardObject = new GameObject("PixelBoard", typeof(RectTransform), typeof(PixelBoardRenderer));
        boardObject.transform.SetParent(boardViewport.transform, false);
        board = boardObject.GetComponent<PixelBoardRenderer>();
        var yarnTexture = Resources.Load<Texture2D>("Textures/yarn_piece");
        var yarnSprite = CreateSprite(yarnTexture);
        var artTexture = LevelArtwork.Acquire(level.levelId);
        if (artTexture != null) approvedArtworkLease = level.levelId;
        else artTexture = Resources.Load<Texture2D>(level.artImageResource);
        board.Build(YarnScapesComposition.Grid(level), YarnScapesComposition.BoardSettings(level, yarnSprite, artTexture), HandleCellClicked);
        viewportInput = boardViewport.gameObject.AddComponent<BoardViewportInput>();
        viewportInput.Initialize(board,new ViewportSettings{NumberZoom=1});
        var saved = progressStore.Get(level.levelId);
        if (!AcceptanceMode && saved != null && saved.filledIndices != null)
        {
            board.RestoreProgress(saved.filledIndices, true);
        }

        var palettePanel = FrameworkUI.Card(canvasRoot,"Palette",.035f,.155f,.93f,.13f);
        ReferenceUI.Place(palettePanel.rectTransform,"gameplay","palette",extraHeight);
        var paletteViewport=FrameworkUI.Panel(palettePanel.transform,"PaletteViewport",Color.clear);
        UIArtV2.Place(paletteViewport.rectTransform,0,0,838,238);paletteViewport.gameObject.AddComponent<RectMask2D>();
        var paletteContent = new GameObject("PaletteContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        paletteContent.transform.SetParent(paletteViewport.transform, false);
        var contentRect = paletteContent.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 0f);
        contentRect.anchorMax = new Vector2(0f, 1f);
        contentRect.pivot = new Vector2(0f, 0.5f);
        contentRect.sizeDelta = Vector2.zero;
        var paletteLayout = paletteContent.GetComponent<HorizontalLayoutGroup>();
        paletteLayout.spacing = 0f;
        paletteLayout.padding = new RectOffset(24, 40, 14, 14);
        paletteLayout.childAlignment = TextAnchor.MiddleCenter;
        paletteLayout.childForceExpandWidth = false;
        paletteLayout.childForceExpandHeight = false;
        paletteContent.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = palettePanel.gameObject.AddComponent<ScrollRect>();
        scroll.content = contentRect;
        scroll.viewport = paletteViewport.rectTransform;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        paletteScroll = scroll;
        if(level.palette.Length>6)
        {
            var more=FrameworkUI.IconButton(palettePanel.transform,"MoreColors",YarnIconKind.Back,0,0,1,1,()=>{scroll.horizontalNormalizedPosition=Mathf.Min(1,scroll.horizontalNormalizedPosition+6f/Mathf.Max(1,level.palette.Length-6));});
            more.GetComponent<ThemeButtonFeedback>().Surface.enabled=false;UIArtV2.Place(more.GetComponent<RectTransform>(),848,80,44,80);
            var arrow=more.GetComponentInChildren<YarnIcon>();arrow.FitToRect=true;UIArtV2.Place(arrow.rectTransform,10,20,20,34);arrow.rectTransform.localEulerAngles=new Vector3(0,0,180);
        }
        paletteButtons = new Button[level.palette.Length];
        paletteOutlets = new RectTransform[level.palette.Length];
        paletteChecks = new GameObject[level.palette.Length];
        paletteLabels = new Text[level.palette.Length];
        for (var i = 0; i < level.palette.Length; i++)
        {
            CreatePaletteButton(paletteContent.transform, i);
        }
        board.SelectColor(selectedColor);

        selectedColorText = CreateText(canvasRoot, "Color 1", 22, TextAnchor.MiddleCenter, MutedInk, rubikMedium);
        Anchor(selectedColorText.rectTransform,new Vector2(.08f,.092f),new Vector2(.92f,.113f),Vector2.zero,Vector2.zero);
        selectedColorText.gameObject.SetActive(false);
        statusText = CreateText(canvasRoot, "Choose a color, tap its number", 43, TextAnchor.MiddleCenter, Ink, rubikMedium);
        ReferenceUI.Place(statusText.rectTransform,"gameplay","instruction",extraHeight);ReferenceUI.Typography(statusText,"gameplay","instruction");
        var resetButton = CreateButton(canvasRoot,"Reset",49,Color.white,Ink);resetButton.name="ResetLevel";
        ReferenceUI.Place(resetButton.GetComponent<RectTransform>(),"gameplay","reset",extraHeight);Round7Surface.Button(resetButton,"gameplay","reset",false);
        ReferenceUI.Icon(resetButton.transform,"gameplay","reset-icon",YarnIconKind.Reset);
        var resetLabel=resetButton.GetComponentInChildren<Text>();UIArtV2.Place(resetLabel.rectTransform,130,28,128,67);ReferenceUI.Typography(resetLabel,"gameplay","reset",new Rect(163,1533,128,67));
        resetButton.onClick.AddListener(AcceptanceMode ? (UnityEngine.Events.UnityAction)ResetLevel : ConfirmReset);
        var saveButton=ReferenceUI.Button(canvasRoot,"gameplay","save","SaveProgress",SaveProgress);
        ReferenceUI.Place(saveButton.GetComponent<RectTransform>(),"gameplay","save",extraHeight);
        ReferenceUI.Icon(saveButton.transform,"gameplay","save-icon",YarnIconKind.Save,YarnTheme.Ivory);
        var zoomOut=FrameworkUI.IconButton(canvasRoot,"ZoomOut",YarnIconKind.Minus,.24f,.305f,.11f,.041f,()=>viewportInput.ZoomBy(1/1.3f));
        ReferenceUI.Place(zoomOut.GetComponent<RectTransform>(),"gameplay","zoom-out",extraHeight);Round7Surface.Button(zoomOut,"gameplay","zoom-out",false);
        var minusIcon=zoomOut.GetComponentInChildren<YarnIcon>();minusIcon.FitToRect=true;UIArtV2.Place(minusIcon.rectTransform,37,33,40,8);
        var fit=FrameworkUI.Button(canvasRoot,"FitBoard","Fit",.39f,.305f,.22f,.041f,()=>viewportInput.Fit());
        ReferenceUI.Place(fit.GetComponent<RectTransform>(),"gameplay","fit",extraHeight);Round7Surface.Button(fit,"gameplay","fit",false);fit.GetComponentInChildren<Text>().fontSize=45;
        ReferenceUI.Icon(fit.transform,"gameplay","fit-icon",YarnIconKind.Fit);
        UIArtV2.Place(fit.GetComponentInChildren<Text>().rectTransform,0,0,244,78);ReferenceUI.Typography(fit.GetComponentInChildren<Text>(),"gameplay","fit");
        var zoomIn=FrameworkUI.IconButton(canvasRoot,"ZoomIn",YarnIconKind.Plus,.65f,.305f,.11f,.041f,()=>viewportInput.ZoomBy(1.3f));

        ReferenceUI.Place(zoomIn.GetComponent<RectTransform>(),"gameplay","zoom-in",extraHeight);Round7Surface.Button(zoomIn,"gameplay","zoom-in",false);
        var plusIcon=zoomIn.GetComponentInChildren<YarnIcon>();plusIcon.FitToRect=true;UIArtV2.Place(plusIcon.rectTransform,36,22,39,39);
        var threadObject = new GameObject("YarnThread", typeof(RectTransform), typeof(YarnThreadGraphic));
        threadObject.transform.SetParent(canvasRoot, false);
        Stretch(threadObject.GetComponent<RectTransform>());
        thread = threadObject.GetComponent<YarnThreadGraphic>();
        var sparkleSprite = CreateSprite(Resources.Load<Texture2D>("Textures/pixel_sparkle_tintable"));
        thread.Initialize(board, sparkleSprite, Resources.Load<Texture2D>("WeaveKit/thread_strip"), new ThreadStyle { SourceExitOffset = new Vector2(90, 120) });
        completionBurst = gameObject.AddComponent<CompletionBurst>();
        completionBurst.Initialize((RectTransform)canvasRoot, CreateSprite(Resources.Load<Texture2D>("Textures/pixel_style_mask_tintable")), sparkleSprite);
        board.StitchStarted += index =>
        {
            thread.Begin(paletteOutlets[selectedColor], index, board.GetColor(selectedColor));
            weavingAudio.Begin(progressStore.Settings.soundEnabled);
        };
        board.StitchReached += index => thread.Reach(index);
        board.FillEnded += HandleFillEnded;
        board.FillCancelled += () => { if (thread != null) thread.Clear(); if (weavingAudio != null) weavingAudio.Stop(); };

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        var music = Resources.Load<AudioClip>("Audio/background_music");
        if (music != null)
        {
            audioSource.clip = music;
            audioSource.volume = 0.14f;
            if (progressStore.Settings.musicEnabled) audioSource.Play();
        }
        effectsSource = gameObject.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        var motionAudio = new GameObject("WeavingSound");
        motionAudio.transform.SetParent(transform, false);
        weavingAudio = motionAudio.AddComponent<WeavingAudio>();
        UpdateProgressText();
        RefreshPalette();
        if (!AcceptanceMode && board.FilledCount == board.TotalCount) ShowCompletionOverlay();
    }

    public void LeaveLevel()
    {
        if (leaving) return;
        SaveCurrentProgress();
        if (progressStore.LastError != null) { statusText.text = "Save failed. Please retry: " + progressStore.LastError; return; }
        leaving = true;
        StopSounds();
        StopAllCoroutines();
        HomeRequested?.Invoke();
    }
    private void SaveCurrentProgress()
    {
        if (!AcceptanceMode && board != null && level != null && progressStore != null)
            progressStore.SaveLevel(level, board.FilledCount, board.FilledCount == board.TotalCount, board.GetFilledIndices());
    }
    private void OnApplicationPause(bool paused)
    {
        if (paused) { StopSounds(); if (!leaving) SaveCurrentProgress(); }
    }
    private void OnDisable() { StopSounds(); }
    private void StopSounds()
    {
        if (weavingAudio != null) weavingAudio.Stop();
        if (effectsSource != null) effectsSource.Stop();
    }
    private void OnApplicationQuit() { if (!leaving) SaveCurrentProgress(); }
    private void ShowGameSettings()
    {
        if(levelPickerOverlay!=null)return;
        var shade=CreatePanel(canvasRoot,"GameSettingsOverlay",new Color(.06f,.15f,.28f,.38f));Stretch(shade.rectTransform);levelPickerOverlay=shade.gameObject;
        var box=FrameworkUI.Card(shade.transform,"SettingsCard",.08f,.3f,.84f,.39f);
        FrameworkUI.Label(box.transform,"Settings",52,.08f,.77f,.84f,.14f,Ink,TextAnchor.MiddleCenter,true);
        FrameworkUI.Label(box.transform,"Music",34,.08f,.56f,.53f,.11f);
        FrameworkUI.Button(box.transform,"GameMusic",progressStore.Settings.musicEnabled?"ON":"OFF",.69f,.56f,.23f,.12f,()=>
        {
            progressStore.Settings.musicEnabled=!progressStore.Settings.musicEnabled;progressStore.SaveSettings();
            if(audioSource!=null){if(progressStore.Settings.musicEnabled)audioSource.Play();else audioSource.Stop();}
            Destroy(levelPickerOverlay);levelPickerOverlay=null;ShowGameSettings();
        },false,progressStore.Settings.musicEnabled);
        FrameworkUI.Label(box.transform,"Weaving sounds",34,.08f,.37f,.58f,.11f);
        FrameworkUI.Button(box.transform,"GameSound",progressStore.Settings.soundEnabled?"ON":"OFF",.69f,.37f,.23f,.12f,()=>
        {
            progressStore.Settings.soundEnabled=!progressStore.Settings.soundEnabled;progressStore.SaveSettings();
            if (!progressStore.Settings.soundEnabled) StopSounds();
            else if (board.IsFilling) weavingAudio.Begin(true);
            Destroy(levelPickerOverlay);levelPickerOverlay=null;ShowGameSettings();
        },false,progressStore.Settings.soundEnabled);
        FrameworkUI.Button(box.transform,"GameSettingsBack","KEEP WEAVING",.08f,.08f,.84f,.17f,()=>{Destroy(levelPickerOverlay);levelPickerOverlay=null;},true);
    }

    private void ConfirmReset()
    {
        if (levelPickerOverlay != null) return;
        var panel = CreatePanel(canvasRoot, "RestartConfirmation", new Color(.98f,.98f,.98f,.98f));
        levelPickerOverlay = panel.gameObject; Stretch(panel.rectTransform);
        var label = CreateText(panel.transform,"Start again?\nThis artwork's progress will be cleared.",32,TextAnchor.MiddleCenter,Ink,rubikRegular);
        Anchor(label.rectTransform,new Vector2(.1f,.52f),new Vector2(.9f,.7f),Vector2.zero,Vector2.zero);
        var cancel = CreateButton(panel.transform,"CANCEL",28,Color.white,Ink); cancel.name = "CancelRestart";
        Anchor(cancel.GetComponent<RectTransform>(),new Vector2(.1f,.35f),new Vector2(.47f,.43f),Vector2.zero,Vector2.zero);
        cancel.onClick.AddListener(()=> { Destroy(levelPickerOverlay); levelPickerOverlay=null; });
        var confirm = CreateButton(panel.transform,"START AGAIN",28,YarnTheme.Coral,YarnTheme.Ivory); confirm.name = "ConfirmRestart";
        Anchor(confirm.GetComponent<RectTransform>(),new Vector2(.53f,.35f),new Vector2(.9f,.43f),Vector2.zero,Vector2.zero);
        confirm.onClick.AddListener(()=> { Destroy(levelPickerOverlay); levelPickerOverlay=null; ResetLevel(); });
    }

    private void ShowLevelPicker()
    {
        if (levelPickerOverlay != null) return;

        var overlay = CreatePanel(canvasRoot, "LevelPickerOverlay", new Color(0.97f, 0.97f, 0.98f, 0.98f));
        levelPickerOverlay = overlay.gameObject;
        Stretch(overlay.rectTransform);

        var heading = CreateText(overlay.transform, "Choose a piece", 34, TextAnchor.MiddleLeft, Ink, rubikBold);
        Anchor(heading.rectTransform, new Vector2(0.08f, 0.91f), new Vector2(0.62f, 0.98f), Vector2.zero, Vector2.zero);
        var close = CreateButton(overlay.transform, "CLOSE", 21, new Color(1f, 1f, 1f, 0.95f), Ink);
        close.name = "CloseLevelPicker";
        Anchor(close.GetComponent<RectTransform>(), new Vector2(0.76f, 0.91f), new Vector2(0.92f, 0.98f), Vector2.zero, Vector2.zero);
        close.onClick.AddListener(() =>
        {
            Destroy(levelPickerOverlay);
            levelPickerOverlay = null;
        });

        var viewport = CreatePanel(overlay.transform, "LevelPickerViewport", new Color(1f, 1f, 1f, 0.7f));
        Anchor(viewport.rectTransform, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.89f), Vector2.zero, Vector2.zero);
        viewport.gameObject.AddComponent<RectMask2D>();

        var contentObject = new GameObject("LevelPickerContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentObject.transform.SetParent(viewport.transform, false);
        var contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.sizeDelta = Vector2.zero;
        var layout = contentObject.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.padding = new RectOffset(14, 14, 14, 14);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = contentRect;
        scroll.viewport = viewport.rectTransform;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        var entries = levelRepository.LoadCatalog();
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            var entryId = entry.levelId;
            var caption = string.IsNullOrEmpty(entry.displayName) ? entryId : entry.displayName;
            var button = CreateButton(contentObject.transform, caption, 20, Color.white, Ink);
            button.name = "Level_" + entryId;
            var element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 72f;
            button.onClick.AddListener(() => RequestLevel(entryId));
        }
    }

    private void Update()
    {
        if (board != null && board.IsFilling) UpdateProgressText();
        if (Input.GetKeyDown(KeyCode.Escape) && HomeRequested != null)
        {
            if (levelPickerOverlay != null) { Destroy(levelPickerOverlay); levelPickerOverlay = null; }
            else LeaveLevel();
        }
    }

    private void ApplyTiledBackground(Image background)
    {
        var texture = Resources.Load<Texture2D>("Textures/play_background_tile_texture");
        if (texture == null)
        {
            return;
        }

        texture.wrapMode = TextureWrapMode.Repeat;
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        ownedSprites.Add(sprite);
        background.sprite = sprite;
        background.type = Image.Type.Tiled;
        background.color = new Color(1f, 1f, 1f, 0.32f);
    }

    private void CreatePaletteButton(Transform parent, int index)
    {
        var button = CreateButton(parent, string.Empty, 20, Color.white, Color.white);
        button.name = "Color_" + (index + 1);
        paletteButtons[index] = button;
        button.transition = Selectable.Transition.None;
        button.GetComponent<Image>().color = Color.clear;
        var selectedFace=button.GetComponent<ThemeButtonFeedback>().Surface;
        selectedFace.Face=YarnTheme.Paper;selectedFace.Edge=YarnTheme.Coral;selectedFace.Depth=0;selectedFace.Radius=55;selectedFace.Stroke=6;
        selectedFace.enabled=false;
        var element = button.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 136.2f;
        element.preferredHeight = 210f;
        var spoolObject=new GameObject("SpoolVisual",typeof(RectTransform));spoolObject.transform.SetParent(button.transform,false);
        var spool=spoolObject.GetComponent<RectTransform>();UIArtV2.Place(spool,14,10,113,181);
        if(index<6)ReferenceUI.Mark(spoolObject,"gameplay","spool-"+(index+1));
        Round7Surface.Spool(spool,board.GetColor(index));
        // Zero-size source anchor touches the outer winding, below the upper flange.
        var outletObject = new GameObject("YarnOutlet", typeof(RectTransform));
        outletObject.transform.SetParent(spool, false);
        var outlet = outletObject.GetComponent<RectTransform>();
        outlet.anchorMin = outlet.anchorMax = new Vector2(.935f, .70f);
        outlet.sizeDelta = outlet.anchoredPosition = Vector2.zero;
        paletteOutlets[index] = outlet;
        var number = CreateText(spool, (index + 1).ToString(), 49, TextAnchor.MiddleCenter, Ink, YarnTheme.Weight(600));
        paletteLabels[index] = number;number.verticalOverflow=VerticalWrapMode.Overflow;
        UIArtV2.Place(number.rectTransform,0,1,113,46);
        var badge=FrameworkUI.Panel(button.transform,"SelectionCheck",YarnTheme.Coral,.58f,.02f,.44f,.30f);
        badge.sprite=FrameworkUI.Rounded;badge.type=Image.Type.Sliced;badge.raycastTarget=false;
        var badgeOutline=badge.gameObject.AddComponent<Outline>();badgeOutline.effectColor=Color.white;badgeOutline.effectDistance=new Vector2(3,-3);
        FrameworkUI.Icon(badge.transform,YarnIconKind.Check,.15f,.16f,.7f,.7f,Color.white);
        paletteChecks[index]=badge.gameObject;badge.gameObject.SetActive(false);
        button.onClick.AddListener(() =>
        {
            SelectColor(index, true);
        });
    }

    private void SelectColor(int index, bool focus, bool playFeedback = true)
    {
        if (board.IsFilling) return;
        selectedColor = index;
        board.SelectColor(index);
        if (focus) viewportInput.FocusColor(index);
        RefreshPalette();
        EnsureSelectedSpoolVisible();
        statusText.text = board.Remaining(index) > 0 ? "Choose a color, tap its number" : "Color complete! Choose another spool";
        if (playFeedback) Play("thread_start");
    }

    private void RefreshPalette()
    {
        for (var i = 0; i < paletteButtons.Length; i++)
        {
            var remaining = board.Remaining(i);
            paletteButtons[i].GetComponent<ThemeButtonFeedback>().Surface.enabled=i==selectedColor;
            paletteChecks[i].SetActive(i==selectedColor);
            paletteLabels[i].text = (i + 1).ToString();
            paletteLabels[i].color = remaining==0 ? MutedInk : Ink;
            paletteButtons[i].interactable = !board.IsFilling && remaining > 0;
        }
        selectedColorText.text = "Color " + (selectedColor + 1) + "  ·  " + board.Remaining(selectedColor) + " stitches left";
    }

    private void EnsureSelectedSpoolVisible()
    {
        Canvas.ForceUpdateCanvases();
        var rect = paletteButtons[selectedColor].GetComponent<RectTransform>();
        var left = rect.anchoredPosition.x - rect.rect.width * rect.pivot.x + paletteScroll.content.anchoredPosition.x;
        var right = left + rect.rect.width;
        var shift = left < 8 ? 8 - left : right > paletteScroll.viewport.rect.width - 8 ? paletteScroll.viewport.rect.width - 8 - right : 0;
        var position = paletteScroll.content.anchoredPosition;
        position.x = Mathf.Clamp(position.x + shift, Mathf.Min(0, paletteScroll.viewport.rect.width - paletteScroll.content.rect.width), 0);
        paletteScroll.content.anchoredPosition = position;
        paletteScroll.StopMovement();
    }

    private void AddSpoolPart(Transform parent, string resource, Vector2 min, Vector2 max, Color color)
    {
        var part = CreatePanel(parent, resource, color);
        part.sprite = CreateSprite(Resources.Load<Texture2D>("Textures/" + resource));
        part.preserveAspect = false;
        part.raycastTarget = false;
        Anchor(part.rectTransform, min, max, Vector2.zero, Vector2.zero);
    }

    private void HandleCellClicked(int index)
    {
        if (board.IsFilling) return;
        if (!board.TryFill(index, selectedColor))
        {
            statusText.text = "Choose the matching color first";
            Play("cluster");
            return;
        }

        statusText.text = "Weaving...";
        RefreshPalette();
    }

    private void HandleFillEnded()
    {
        thread.End();
        weavingAudio.End();
        UpdateProgressText();
        if (!AcceptanceMode) progressStore.SaveLevel(level, board.FilledCount, board.FilledCount == board.TotalCount, board.GetFilledIndices());
        RefreshPalette();
        if (board.FilledCount == board.TotalCount)
        {
            viewportInput.Fit();
            StartCoroutine(CompleteRoutine());
        }
        else if (board.Remaining(selectedColor) == 0 && progressStore.Settings.autoSwitchColor)
        {
            for (var i = 1; i < level.palette.Length; i++)
            {
                var next = (selectedColor + i) % level.palette.Length;
                if (board.Remaining(next) > 0) { SelectColor(next, true, false); break; }
            }
        }
        else statusText.text = "Keep weaving, or choose another color";
    }

    private IEnumerator CompleteRoutine()
    {
        yield return new WaitForSecondsRealtime(level.completionDelaySeconds);
        if (!AcceptanceMode) progressStore.SaveLevel(level, board.FilledCount, true, board.GetFilledIndices());
        statusText.text = "Beautifully woven!";
        Play("sound_finished");
        completionBurst.Play();
        if (LevelCompleted != null && !AcceptanceMode) { LevelCompleted(level.levelId); yield break; }
        ShowCompletionOverlay();
    }

    private void ShowCompletionOverlay()
    {
        if (completionOverlay != null)
        {
            return;
        }

        completionOverlay = new GameObject("CompletionOverlay", typeof(RectTransform), typeof(Image));
        completionOverlay.transform.SetParent(canvasRoot, false);
        var image = completionOverlay.GetComponent<Image>();
        image.color = new Color(0.98f, 0.98f, 0.98f, 0.97f);
        Stretch(completionOverlay.GetComponent<RectTransform>());
        var label = CreateText(completionOverlay.transform, "Beautifully woven!", 46, TextAnchor.MiddleCenter, Ink, rubikBold);
        Anchor(label.rectTransform, new Vector2(0.1f, 0.52f), new Vector2(0.9f, 0.72f), Vector2.zero, Vector2.zero);
        var close = CreateButton(completionOverlay.transform, "CONTINUE", 32, YarnTheme.Coral, YarnTheme.Ivory);
        Anchor(close.GetComponent<RectTransform>(), new Vector2(0.3f, 0.34f), new Vector2(0.7f, 0.45f), Vector2.zero, Vector2.zero);
        close.onClick.AddListener(() =>
        {
            Destroy(completionOverlay);
            completionOverlay = null;
        });
    }

    private void ResetLevel()
    {
        StopSounds();
        StopAllCoroutines();
        completionBurst.Cancel();
        if (completionOverlay != null)
        {
            Destroy(completionOverlay);
            completionOverlay = null;
        }
        board.ResetBoard();
        thread.Clear();
        selectedColor = 0;
        board.SelectColor(0);
        viewportInput.Fit();
        paletteScroll.horizontalNormalizedPosition = 0;
        paletteScroll.StopMovement();
        RefreshPalette();
        statusText.text = "Choose a color, tap its number";
        if (!AcceptanceMode) progressStore.SaveLevel(level, 0, false, board.GetFilledIndices());
        UpdateProgressText();
    }

    private void SaveProgress()
    {
        if (!AcceptanceMode) progressStore.SaveLevel(level, board.FilledCount, board.FilledCount == board.TotalCount, board.GetFilledIndices());
        statusText.text = progressStore.LastError == null ? "Progress saved" : "Save failed: " + progressStore.LastError;
    }

    private void UpdateProgressText()
    {
        if (progressText != null && board != null)
        {
            var progress = board.TotalCount == 0 ? 0 : Mathf.RoundToInt(board.FilledCount * 100f / board.TotalCount);
            progressText.text = progress + "%";
            if(progressFill!=null)FrameworkUI.SetProgress(progressFill,progress/100f);
        }
    }

    private void Play(string clipName)
    {
        var clip = Resources.Load<AudioClip>("Audio/" + clipName);
        if (clip != null && effectsSource != null && progressStore.Settings.soundEnabled)
        {
            effectsSource.PlayOneShot(clip, 0.8f);
        }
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

    private static Image CreatePanel(Transform parent, string name, Color color)
    {
        var objectInstance = new GameObject(name, typeof(RectTransform), typeof(Image));
        objectInstance.transform.SetParent(parent, false);
        objectInstance.GetComponent<Image>().color = color;
        return objectInstance.GetComponent<Image>();
    }

    private static Text CreateText(Transform parent, string value, int size, TextAnchor alignment, Color color, Font font)
    {
        var objectInstance = new GameObject("Text", typeof(RectTransform), typeof(ReferenceLabel));
        objectInstance.transform.SetParent(parent, false);
        var text = objectInstance.GetComponent<Text>();
        text.text = value;
        text.font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private static Button CreateButton(Transform parent,string caption,int size,Color backgroundColor,Color textColor)
    {
        var primary=backgroundColor==YarnTheme.Coral;
        var button=FrameworkUI.Button(parent,"Button",caption,0,0,1,1,null,primary);
        var text=button.GetComponentInChildren<Text>();
        if(text!=null){text.font=YarnTheme.Bold;text.fontSize=size;text.color=primary?YarnTheme.Ivory:textColor;}
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
