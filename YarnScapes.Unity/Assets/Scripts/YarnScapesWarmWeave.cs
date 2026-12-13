using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Presentation;
using YarnScapes.Presentation.Blueprint;

public sealed partial class YarnScapesRuntime
{
    private Canvas weaveCanvas;
    private ApprovedWarmFrame weaveFrame;
    private RectTransform logicalViewport, chromeLayer, palettePanel, paletteHeader;
    private Image boardWindow;
    private ViewportSettings viewportSettings;
    private bool rebuildingGameOverlay;
    private WarmTransitions standaloneTransitions;
    private Button previousColors, moreColors;
    private Vector2Int lastScreen;
    private Rect lastSafe;
    private RectTransform[] materials;

    private static float Unit(float value) => Mathf.Floor(value * 64) / 64;

    private static void Position(RectTransform rect,float x,float top,float width,float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x,-top);
        rect.sizeDelta = new Vector2(Mathf.Max(0,width),Mathf.Max(0,height));
    }

    private void CreateWeaveShell()
    {
        weaveFrame = WarmUI.Frame(transform,"Canvas","PortraitFrame",false,out weaveCanvas,out logicalViewport);
        canvasRoot = weaveFrame.Content;
        chromeLayer = WarmUI.Box(weaveFrame.Content,"WeaveChrome",0,0,1,1);
        var view = WarmUI.Box(weaveFrame.Content,"BoardViewport",0,0,1,1);
        boardWindow = view.gameObject.AddComponent<Image>();
        boardWindow.color = Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
    }

    private RectTransform CreateOverlay(string id)
    {
        var page=WarmUI.Box(weaveFrame.Content,id,0,0,0,0);
        Stretch(page);
        page.gameObject.AddComponent<Image>().color=WarmUI.Paper;
        if (logicalViewport.offsetMin.y>0)
        {
            var paper=WarmUI.Box(page,"BottomPaper",0,page.rect.height,page.rect.width,logicalViewport.offsetMin.y)
                .gameObject.AddComponent<Image>();
            paper.color=WarmUI.Paper;
            paper.raycastTarget=false;
        }
        WarmOverlayFade.Enter(page.gameObject,rebuildingGameOverlay);
        return page;
    }

    private void CreatePaletteStrip()
    {
        palettePanel = WarmUI.Box(weaveFrame.Content,"Palette",0,0,1,1);
        var trayPaper = palettePanel.gameObject.AddComponent<Image>();
        trayPaper.color = Color.clear;
        trayPaper.raycastTarget = false;
        paletteHeader = WarmUI.Box(palettePanel,"PaletteHeader",0,0,1,1);
        var clip = WarmUI.Box(palettePanel,"PaletteViewport",0,0,1,1);
        clip.gameObject.AddComponent<Image>().color=Color.clear;
        clip.gameObject.AddComponent<RectMask2D>();
        paletteScroll = palettePanel.gameObject.AddComponent<ScrollRect>();
        paletteScroll.viewport = clip;
        paletteScroll.content = WarmUI.Box(clip,"PaletteContent",0,0,1,1);
        paletteScroll.horizontal = true;
        paletteScroll.vertical = false;
        paletteScroll.movementType = ScrollRect.MovementType.Clamped;
        paletteScroll.scrollSensitivity = 32;
        previousColors = PalettePager("PreviousColors", -1);
        moreColors = PalettePager("MoreColors", 1);
        paletteScroll.onValueChanged.AddListener(UpdatePalettePager);

        materials = new RectTransform[level.palette.Length];
        numberMarks = new RectTransform[level.palette.Length];
    }

    private Button PalettePager(string id,int direction)
    {
        var host=WarmUI.Box(palettePanel,id,0,0,44,44);
        WarmUI.Arrow(host,11,11,WarmUI.Green,direction<0);
        return WarmUI.Hit(host,() =>
        {
            float over=paletteScroll.content.rect.width-paletteScroll.viewport.rect.width;
            if (over<=0) return;
            paletteScroll.StopMovement();
            paletteScroll.horizontalNormalizedPosition=Mathf.Clamp01(paletteScroll.horizontalNormalizedPosition+
                direction*paletteScroll.viewport.rect.width/over);
            UpdatePalettePager(paletteScroll.normalizedPosition);
        });
    }

    private void UpdatePalettePager(Vector2 position)
    {
        if (!previousColors || !moreColors) return;
        previousColors.interactable=position.x>.001f;
        moreColors.interactable=position.x<.999f;
    }

    private void CreatePaletteButton(Transform parent,int index)
    {
        var hit = WarmUI.Box((RectTransform)parent,"Color_"+(index+1),0,0,44,72);
        var target = hit.gameObject.AddComponent<Image>();
        target.color = Color.clear;
        var button = hit.gameObject.AddComponent<Button>();
        WarmButtonMotion.Attach(button);
        button.targetGraphic=target;
        button.transition=Selectable.Transition.None;
        button.onClick.AddListener(()=>SelectColor(index));
        paletteButtons[index]=button;

        var material=materials[index]=WarmUI.Box(hit,"Material",0,0,54,65);
        var ring=B2UI.Panel(material,"SelectionRing",0,0,54,65,"#FFF4DF",18,"#26704D",2);
        paletteChecks[index]=ring.gameObject;
        var visual=WarmUI.Box(material,"SpoolVisual",0,0,31,49);
        visual.anchorMin=visual.anchorMax=visual.pivot=Vector2.one*.5f;
        visual.anchoredPosition=Vector2.zero;
        reels[index]=WoundSpoolGraphic.Create(visual,board.GetColor(index));
        reels[index].SetSupply(board.Remaining(index),reelCapacities[index]);

        if (reels[index].mainTexture is RenderTexture winding)
            B2GameShadow.Add(visual,winding,2,.145f);
        var mark=numberMarks[index]=B2UI.Panel(hit,"NumberMark",0,0,26,26,"#FBE1C7",10,"#F3BA82");
        mark.anchorMin=mark.anchorMax=mark.pivot=new Vector2(.5f,0);
        var label=B2UI.Text(hit,"Number",(index+1).ToString(),0,0,44,26,16,500,"#35483A",TextAnchor.MiddleCenter);
        label.rectTransform.anchorMin=label.rectTransform.anchorMax=label.rectTransform.pivot=new Vector2(.5f,0);
        paletteLabels[index]=label;
    }

    private RectTransform[] numberMarks;
    private const string GameGreen="#236E4B";
    private const TextAnchor Center=TextAnchor.MiddleCenter;

    // Fit the entire playable grid, excluding only symmetric empty margins.
    // Leave room for the raised yarn edges. The grid, artwork and hit testing
    // continue to share the same transform, including at 1x.
    private static Vector2 PatternFitFraction(LevelDefinition pattern)
    {
        int w=pattern.width, h=pattern.height;
        int emptyX=w, emptyY=h;
        for (int i=0;i<pattern.cells.Length;i++)
        {
            int color=pattern.cells[i];
            if (color<0 || color==pattern.emptyCellValue) continue;
            int x=i%w, y=i/w;
            emptyX=Mathf.Min(emptyX,Mathf.Min(x,w-1-x));
            emptyY=Mathf.Min(emptyY,Mathf.Min(y,h-1-y));
        }
        if (emptyX==w) return Vector2.one;
        float Visible(int empty, int dimension) =>
            Mathf.Clamp(1-2*Mathf.Max(0,empty-1.25f)/dimension,.8f,1f);
        return new Vector2(Visible(emptyX,w),Visible(emptyY,h));
    }

    // Only the explicit settings action may focus a stitch. Changing spools or
    // finishing a region must leave both the gesture anchor and zoom untouched.
    private void FindStitch()
    {
        if (!viewportInput.enabled || completing) return;
        if (board.SelectedColor < 0)
        {
            ShowWeaveFeedback("Choose a spool first");
            return;
        }
        int cell=board.FindAvailable(board.SelectedColor);
        if (cell>=0) viewportInput.FocusCell(cell);
    }

    private void DrawGameHeader(float width, float height)
    {
        var mast=WarmUI.Box(chromeLayer,"WeaveMast",0,0,width,height);
        float center=height*.5f;
        const float edge=13, buttonSize=44, gap=12;
        RectTransform RoundButton(string name, float x)
        {
            var button=WarmUI.Box(mast,name,x,center-buttonSize/2,buttonSize,buttonSize);
            B2UI.Panel(button,"Shadow",1,2.5f,42,42,"#364C3018",21);
            B2UI.Panel(button,"Face",1,1,42,42,"#FFFFFF",21,"#DBE1D6");
            return button;
        }

        var back=RoundButton(HomeRequested!=null?"BackHome":"LevelPicker",edge);
        var arrow=B2UI.Skin(back,"BackArrow","back",8,9,26,26);
        WarmUI.Hit(back,()=>{if(HomeRequested!=null) LeaveLevel();else ShowLevelPicker();},arrow);
        if (!settlement)
        {
            var gear=RoundButton("GameSettings",width-edge-buttonSize);
            WarmUI.Hit(gear,ShowGameSettings,B2UI.Skin(gear,"Gear","gear",8,8,28,28));
        }

        // A fixed label slot keeps the bar length stable from 0% through 100%.
        const float inset=edge+buttonSize+gap, labelWidth=46, barHeight=12;
        float barWidth=width-2*inset-labelWidth-6;
        var track=B2UI.Panel(mast,"GameProgress",inset,center-barHeight/2,barWidth,barHeight,"#D7E5D6",barHeight/2);
        var fill=WarmUI.Box(track,"Fill",0,0,0,barHeight);
        progressFill=WarmUI.Surface(fill,B2UI.C(GameGreen),barHeight/2);
        progressPercent=B2UI.Text(mast,"StitchedPercent","",width-inset-labelWidth,center-12,
            labelWidth,24,16,700,GameGreen,Center,-.3f);
        displayedStitches=-1;
        UpdateProgressBar();
    }

    private void DrawGameBoard(float width,float boardTop,float boardH)
    {
        const float inset=7, padding=12;
        float boardW=width-2*inset;
        var panel=WarmUI.Box(chromeLayer,"BoardPanel",inset,boardTop,boardW,boardH);
        B2UI.Skin(panel,"BoardMat","gameBoard",0,0,boardW,boardH);
        Position(boardWindow.rectTransform,inset+1,boardTop+padding,boardW-2,Mathf.Max(1,boardH-2*padding));
    }

    private void DrawPalette(float width,float trayTop,float trayHeight,float bottomInset,bool compact)
    {
        Position(palettePanel,0,trayTop,width,trayHeight+bottomInset);
        Position(paletteHeader,0,0,width,trayHeight+bottomInset);
        B2UI.Skin(paletteHeader,"TraySurface","gameTray",0,0,width,trayHeight+bottomInset);
        float stripW=width-28,stripX=14;
        int columns=Mathf.Clamp(Mathf.FloorToInt(stripW/48),1,6);
        bool paged=paletteButtons.Length>columns;
        previousColors.gameObject.SetActive(paged);
        moreColors.gameObject.SetActive(paged);
        float buttonHeight=compact?85:97;
        float stripY=(trayHeight-buttonHeight)*.5f;
        if (paged)
        {
            Position((RectTransform)previousColors.transform,4,stripY+(buttonHeight-44)*.5f,44,44);
            Position((RectTransform)moreColors.transform,width-48,stripY+(buttonHeight-44)*.5f,44,44);
            stripW=Mathf.Max(1,width-96);
            stripX=48;
            columns=Mathf.Clamp(Mathf.FloorToInt(stripW/57),1,6);
        }
        Position(paletteScroll.viewport,stripX,stripY,stripW,buttonHeight);
        float slotW=Mathf.Min(stripW/columns,57);
        float stride=(stripW-slotW)/Mathf.Max(1,columns-1);
        float stripContent=Mathf.Max(stripW,stride*(paletteButtons.Length-1)+slotW);
        Position(paletteScroll.content,0,0,stripContent,buttonHeight);
        for (int i=0;i<paletteButtons.Length;i++)
        {
            float x=Unit(i*stride);
            Position((RectTransform)paletteButtons[i].transform,x,0,slotW,buttonHeight);
            float s=Mathf.Min((slotW-2)/54,(buttonHeight-32)/65);
            Position(materials[i],(slotW-54*s)*.5f,0,54,65);
            materials[i].localScale=Vector3.one*s;
        }
        RefreshPalette();
        EnsureSelectedSpoolVisible();
        UpdatePalettePager(paletteScroll.normalizedPosition);
    }

    private static void ClearDecorations(RectTransform parent)
    {
        for(int i=parent.childCount-1;i>=0;i--)
        {
            var child=parent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private void LayoutWeave()
    {
        lastScreen=new Vector2Int(Screen.width,Screen.height);
        lastSafe=Screen.safeArea;
        float scale=WarmLibraryDisplay.LogicalScale();
        weaveCanvas.scaleFactor=scale;
        var safe=lastSafe;
        if (safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
        float bottomInset=safe.yMin/scale;
        logicalViewport.offsetMin=new Vector2(safe.xMin/scale,bottomInset);
        logicalViewport.offsetMax=new Vector2((safe.xMax-Screen.width)/scale,(safe.yMax-Screen.height)/scale);
        weaveFrame.Configure(false,bottomInset);
        Canvas.ForceUpdateCanvases();
        float width=weaveFrame.Content.rect.width, height=weaveFrame.Content.rect.height;
        bool compact=height<765;
        float trayHeight=compact?109:125;
        float trayTop=height-trayHeight;
        float boardTop=compact?56:68;

        ClearDecorations(chromeLayer);
        ClearDecorations(paletteHeader);
        Position(chromeLayer,0,0,width,height);
        DrawGameHeader(width,boardTop);
        DrawGameBoard(width,boardTop,trayTop-8-boardTop);
        DrawPalette(width,trayTop,trayHeight,bottomInset,compact);
        if (viewportInput.Zoom<=1f) viewportInput.Fit();

        if (levelPickerOverlay)
        {
            string overlay=levelPickerOverlay.name;
            if (overlay=="GameSettingsOverlay" || overlay=="LevelPickerOverlay")
            {
                rebuildingGameOverlay=true;
                try
                {
                    CloseGameOverlay();
                    if (overlay=="GameSettingsOverlay") ShowGameSettings(); else ShowLevelPicker();
                }
                finally { rebuildingGameOverlay=false; }
            }
        }
    }
}
