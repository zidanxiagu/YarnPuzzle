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
    private static Sprite circle;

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
        trayPaper.color = Color.white;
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
        // The spool dial is the face, and a colour has no caption: without an explicit spoken
        // name a screen reader announces "Color_4".
        WarmUI.Prepare(button,target,"#"+(index+1)+" "+WarmText.Get("weave.yarnColors"),motion:true,transition:null);
        button.onClick.AddListener(()=>SelectColor(index));
        paletteButtons[index]=button;

        var material=materials[index]=WarmUI.Box(hit,"Material",0,0,46,46);
        var ring = Disc(material,"SelectionRing",WarmUI.Green);
        Stretch(ring.rectTransform);
        var inset = Disc(ring.rectTransform,"SelectedMat",new Color32(241,244,233,255));
        Stretch(inset.rectTransform);
        inset.rectTransform.offsetMin=new Vector2(2,2);
        inset.rectTransform.offsetMax=new Vector2(-2,-2);
        paletteChecks[index]=ring.gameObject;
        var visual=WarmUI.Box(material,"SpoolVisual",0,0,30,37);
        visual.anchorMin=visual.anchorMax=visual.pivot=Vector2.one*.5f;
        visual.anchoredPosition=Vector2.zero;
        reels[index]=WoundSpoolGraphic.Create(visual,board.GetColor(index));
        reels[index].SetSupply(board.Remaining(index),reelCapacities[index]);

        var label = WarmUI.Box(hit,"Number",0,0,44,20).gameObject.AddComponent<Text>();
        label.text = (index+1).ToString();
        label.font = WarmLibraryFonts.PageRubik(500);
        label.fontSize = Mathf.RoundToInt(WarmLibraryFonts.BodySize);
        label.color = WarmUI.Ink;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.supportRichText = false;
        label.raycastTarget = false;
        paletteLabels[index]=label;
    }

    private static Image Disc(RectTransform parent,string name,Color color)
    {
        if (!circle)
        {
            const int side=128;
            var texture=new Texture2D(side,side,TextureFormat.RGBA32,false);
            var pixels=new Color32[side*side];
            for (int y=0;y<side;y++)
            for (int x=0;x<side;x++)
            {
                float radius=new Vector2(x+.5f-side*.5f,y+.5f-side*.5f).magnitude;
                pixels[y*side+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(side*.5f+.5f-radius)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            circle=Sprite.Create(texture,new Rect(0,0,side,side),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }
        var img=WarmUI.Box(parent,name,0,0,1,1).gameObject.AddComponent<Image>();
        img.sprite=circle;
        img.color=color;
        img.raycastTarget=false;
        return img;
    }

    // Browser border-radius backgrounds snap their two paint edges to logical pixels;
    // the image and the interaction area keep their own fractional grid coordinates.
    private static void AlignSpoolDisk(RectTransform rect,float originX,float originY,float x,float y,float size)
    {
        float left=Mathf.Floor(originX+x+.5f), top=Mathf.Floor(originY+y+.5f);
        float right=Mathf.Floor(originX+x+size+.5f), bottom=Mathf.Floor(originY+y+size+.5f);
        Position(rect,left-originX,top-originY,right-left,bottom-top);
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
        var logical=logicalViewport.rect.size;
        bool compact=logical.y<=710,wide=logical.x>=520;
        float edge=wide?25:16, textInset=edge+4, trayInset=wide?28:13;
        const float numberHeight=20, numberGap=2;
        float buttonHeight=(compact?46:54)+numberGap+numberHeight;
        float headHeight=Unit(WarmLibraryFonts.FeatureSize*1.2f);
        float trayTopInset=compact?7:10, stripGap=compact?4:5;
        float trayHeight=1+trayTopInset+headHeight+stripGap+buttonHeight+Mathf.Max(0,8-bottomInset);
        float trayTop=height-trayHeight;

        ClearDecorations(chromeLayer);
        ClearDecorations(paletteHeader);
        Position(chromeLayer,0,0,width,height);
        // Mast uses the shared page padding; the weave page indents four more units from its board.
        float mastDelta=textInset-WarmUI.Padding(logical.x);
        var mast=WarmUI.Box(chromeLayer,"WeaveMast",mastDelta,0,width-2*mastDelta,compact?58:76);
        var origin=GetComponentInParent<YarnScapesApp>();
        string returnLabel=origin && origin.Tab==HomeTab.My?WarmText.Get("weave.backCollection")
            :origin && origin.Tab==HomeTab.Daily?WarmText.Get("weave.backDaily"):WarmText.Get("weave.backLibrary");
        float mastHeight=WarmUI.Mast(mast,logical.x,logical.y,settlement ? (System.Action)null : ShowGameSettings,
            ()=>{if(HomeRequested!=null) LeaveLevel();else ShowLevelPicker();},
            HomeRequested!=null?"BackHome":"LevelPicker",returnLabel,"GameSettings");
        float titleTop=mastHeight+7;
        float titleWidth=width-2*textInset;
        string title=YarnScapesApp.FriendlyTitle(level.levelId,level.displayName);
        float titleHeight=WarmUI.Title(chromeLayer,title,logical.x,textInset,titleTop-1,titleWidth,"WeaveTitle");
        float textTop=titleTop+titleHeight+12;
        progressText=WarmUI.Label(chromeLayer,"StitchProgress","",textInset,textTop,titleWidth,17,14,WarmUI.Muted);
        progressText.font=Resources.Load<Font>("Fonts/WarmProgressFiguresRegular");
        var track=WarmUI.Box(chromeLayer,"GameProgress",textInset,textTop+25,titleWidth,4);
        // Rail then trough, matching the featured card. The baked 1.31:1 track was invisible.
        var trackRail=WarmUI.Box(chromeLayer,"GameProgressRail",textInset-1,textTop+24,titleWidth+2,6);
        WarmLibraryPrimitives.Paint(trackRail,WarmLibraryPrimitives.Kind.Track).color=WarmLibraryPrimitives.TrackRail;
        var trackInk=WarmLibraryPrimitives.Paint(track,WarmLibraryPrimitives.Kind.Track).rectTransform;
        var fillSlot=WarmUI.Box(trackInk,"Fill",0,0,trackInk.rect.width,4);
        progressFill=WarmLibraryPrimitives.Paint(fillSlot,WarmLibraryPrimitives.Kind.Fill);
        displayedStitches=-1;
        UpdateProgressText();

        float boardTop=textTop+44;
        float boardW=width-2*edge, boardH=Mathf.Max(1,trayTop-16-boardTop);
        var panel=WarmUI.Box(chromeLayer,"BoardPanel",edge,boardTop,boardW,boardH);
        // The drawing board shares the 9-unit hero outline, around a 4-unit inner mat.
        WarmLibraryPrimitives.Paint(panel,WarmLibraryPrimitives.Kind.Hero);
        var mat=WarmUI.Box(panel,"BoardMat",6,6,boardW-12,boardH-12);
        WarmLibraryPrimitives.Paint(mat,WarmLibraryPrimitives.Kind.CardMat);
        Position(boardWindow.rectTransform,edge+6,boardTop+6,boardW-12,boardH-12);
        viewportSettings.Padding=.06f*Mathf.Min(mat.rect.width,mat.rect.height);

        // Extend only the tray paper beneath the home indicator. All hit targets stay in the safe frame.
        Position(palettePanel,0,trayTop,width,trayHeight+bottomInset);
        Position(paletteHeader,0,0,width,1+trayTopInset+headHeight+stripGap);
        var border=WarmUI.Box(paletteHeader,"Divider",0,0,width,1).gameObject.AddComponent<Image>();
        border.color=WarmUI.Line;
        border.raycastTarget=false;
        float headTop=1+trayTopInset, headX=trayInset+5, headWidth=width-2*headX;
        WarmUI.Label(paletteHeader,"YarnColors",WarmText.Get("weave.yarnColors"),headX,headTop,headWidth,headHeight,
            WarmLibraryFonts.FeatureSize,WarmUI.Ink,false,500);
        float stripW=width-2*trayInset;
        int columns=Mathf.Max(1,Mathf.Min(6,Mathf.FloorToInt((stripW+4)/48)));
        bool paged=paletteButtons.Length>columns;
        previousColors.gameObject.SetActive(paged);
        moreColors.gameObject.SetActive(paged);
        float stripX=trayInset, stripY=headTop+headHeight+stripGap;
        if (paged)
        {
            Position((RectTransform)previousColors.transform,trayInset,stripY+(buttonHeight-44)*.5f,44,44);
            Position((RectTransform)moreColors.transform,width-trayInset-44,stripY+(buttonHeight-44)*.5f,44,44);
            stripW=Mathf.Max(1,stripW-88);
            stripX+=44;
            columns=Mathf.Max(1,Mathf.Min(6,Mathf.FloorToInt((stripW+4)/48)));
        }
        Position(paletteScroll.viewport,stripX,stripY,stripW,buttonHeight);
        float slotW=Mathf.Max(44,(stripW+4)/columns-4);
        float stripContent=Mathf.Max(stripW,(slotW+4)*paletteButtons.Length-4);
        Position(paletteScroll.content,0,0,stripContent,buttonHeight);
        for(int i=0;i<paletteButtons.Length;i++)
        {
            float slotX=Unit((slotW+4)*i);
            float cellW=Unit((slotW+4)*(i+1))-4-slotX;
            Position((RectTransform)paletteButtons[i].transform,slotX,0,cellW,buttonHeight);
            float disk=Mathf.Min(compact?46:54,cellW);
            float top=Unit((buttonHeight-disk-numberGap-numberHeight)*.5f), diskX=Unit((cellW-disk)*.5f);
            Position(materials[i],diskX,top,disk,disk);
            float originX=stripX+slotX, originY=trayTop+stripY;
            var selectionRing=paletteChecks[i].GetComponent<Image>();
            AlignSpoolDisk(selectionRing.rectTransform,originX+diskX,originY+top,0,0,disk);
            WarmSpoolSelectionRing.StyleRing(selectionRing,circle,weaveCanvas.scaleFactor);
            var reel=(RectTransform)reels[i].transform.parent;
            float centerX=originX+diskX+disk*.5f, centerY=originY+top+disk*.5f;
            float imageH=Unit(disk*.81f), imageW=imageH*125/200;
            float left=Mathf.Floor(centerX-imageW*.5f+.5f), right=Mathf.Floor(centerX+imageW*.5f+.5f);
            float upper=Mathf.Floor(centerY-imageH*.5f+.5f), lower=Mathf.Floor(centerY+imageH*.5f+.5f);
            reel.sizeDelta=new Vector2(right-left,lower-upper);
            reel.anchoredPosition=new Vector2((left+right)*.5f-centerX,centerY-(upper+lower)*.5f);
            Position(paletteLabels[i].rectTransform,0,top+disk+numberGap,cellW,numberHeight);
        }
        RefreshPalette();
        EnsureSelectedSpoolVisible();
        UpdatePalettePager(paletteScroll.normalizedPosition);
        // The weaving chrome has its own keyboard order: board settings, picker, palette pager,
        // spools. Registered after layout so every pager and spool rect is final.
        WarmFocus.Begin(weaveFrame.Content);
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
