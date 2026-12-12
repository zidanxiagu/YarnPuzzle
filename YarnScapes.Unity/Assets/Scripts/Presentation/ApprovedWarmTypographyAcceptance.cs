using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WeaveKit.Unity;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
        private static readonly bool TypeReview = Array.IndexOf(Environment.GetCommandLineArgs(),"--warm-type-review")>=0;
        private static readonly bool SpoolReview = Array.IndexOf(Environment.GetCommandLineArgs(),"--warm-spool-review")>=0;

        private static Button[] SpoolButtons() => FindObjectsOfType<Button>()
            .Where(b=>b.name.StartsWith("Color_",StringComparison.Ordinal))
            .OrderBy(b=>int.Parse(b.name.Substring(6))).ToArray();

        private static bool SelectionMatches(PixelBoardRenderer board,int number)
        {
            var buttons=SpoolButtons();
            return board.SelectedColor==number-1 && buttons.Length>=number &&
                buttons.All(b=>
                {
                    var ring=b.transform.Find("Material/SelectionRing");
                    return ring && ring.gameObject.activeInHierarchy==(b.name=="Color_"+number);
                }) &&
                !FindObjectsOfType<Text>().Any(t=>t.text.StartsWith("Spool ",StringComparison.OrdinalIgnoreCase)
                    && t.text.EndsWith(" selected",StringComparison.OrdinalIgnoreCase));
        }

        [Serializable] private sealed class TypeSample
        {
            public string id,owner,text,asset,ink;
            public float fontSize;
            public int generatedLines;
            public Rect bounds;
            public bool isSpool;
        }

        [Serializable] private sealed class TypePage
        {
            public string screenshotSHA256,buildGUID,headingRegular,headingBold;
            public TypeSample[] labels;
            public Rect tray,board;
        }

        private static Rect TopPixels(RectTransform rect)
        {
            if(!rect) return Rect.zero;
            var p=ScreenRect(rect);
            return new Rect(p.xMin,Screen.height-p.yMax,p.width,p.height);
        }

        private static void SaveTypeObservations(string stem,Frame frame)
        {
            var viewport=new Rect(0,0,Screen.width,Screen.height);
            var text=FindObjectsOfType<Text>().Where(t=>t.enabled && t.font && t.text.Length>0 &&
                t.GetComponentInParent<Canvas>() && TopPixels(t.rectTransform).Overlaps(viewport));
            var labels=text.Select(t=>
            {
                var button=t.GetComponentInParent<Button>();
                return new TypeSample {id=t.name,owner=button?button.name:t.transform.parent.name,
                    text=t.text,asset=t.font.name,fontSize=t.fontSize,generatedLines=t.cachedTextGenerator.lineCount,ink=ColorUtility.ToHtmlStringRGBA(t.color),
                    bounds=TopPixels(t.rectTransform),isSpool=button && button.name.StartsWith("Color_",StringComparison.Ordinal)};
            }).OrderBy(t=>t.owner,StringComparer.Ordinal).ThenBy(t=>t.id,StringComparer.Ordinal).ToArray();
            var meta=new TypePage {screenshotSHA256=frame.sha256,buildGUID=frame.buildGUID,labels=labels,
                headingRegular=WarmLibraryFonts.HeadingSource(false),headingBold=WarmLibraryFonts.HeadingSource(true),
                tray=TopPixels(GameObject.Find("Palette")?.GetComponent<RectTransform>()),
                board=TopPixels(GameObject.Find("BoardViewport")?.GetComponent<RectTransform>())};
            File.WriteAllText(stem+".type.json",JsonUtility.ToJson(meta,true));
        }

        private IEnumerator RunSpoolReview()
        {
            bool dense=Array.IndexOf(Environment.GetCommandLineArgs(),"--warm-dense-fixture")>=0;
            foreach (var size in Sizes)
            {
                yield return SizeForReview(size);
                if(app.Progress.Get(Sunflower)!=null) app.Progress.DeleteLevel(Sunflower);
                yield return UseVisible("TabDaily");
                yield return UseVisible("TabLibrary");
                bool longSample=dense && size.x==376;
                if (longSample)
                {
                    var card=GameObject.Find(CardPrefix+Sunflower).GetComponent<Button>();
                    var scroll=card.GetComponentInParent<ScrollRect>();
                    for(int k=0;k<24 && !FindHit(card,out _,out _);k++)
                    {Swipe(scroll,false,true);yield return null;yield return new WaitForEndOfFrame();}
                    var title=card.transform.Find("PieceTitle").GetComponent<Text>();
                    var status=card.transform.Find("PieceStatus").GetComponent<Text>();
                    var body=ScreenRect(card.GetComponent<RectTransform>());
                    var visible=ScreenRect(scroll.viewport);
                    float move=(body.center.y-visible.center.y)/scroll.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
                    scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+move/Mathf.Max(1,scroll.content.rect.height-scroll.viewport.rect.height));
                    scroll.StopMovement();
                    yield return null;yield return new WaitForEndOfFrame();
                    if (title.cachedTextGenerator.lineCount<2 || TopPixels(title.rectTransform).yMax>TopPixels(status.rectTransform).yMin+.1f)
                        throw new InvalidOperationException("Dense card title does not wrap above status: "+title.text);
                    yield return Capture("long-title-card",size);
                }
                yield return UseVisible(CardPrefix+Sunflower);
                yield return Await(()=>Reachable("Color_1") && FindObjectOfType<PixelBoardRenderer>(),"spool review board");
                var board=FindObjectOfType<PixelBoardRenderer>();
                var buttons=SpoolButtons();
                var initial=board.GetFilledIndices();
                var labels=buttons.Select(b=>b.transform.Find("Number")?.GetComponent<Text>()).ToArray();
                review=new LibraryRun{scene=SceneManager.GetActiveScene().name,buildGUID=Application.buildGUID,
                    unityVersion=Application.unityVersion,logicalWidth=size.x,logicalHeight=size.y};
                reviewPath=Path.Combine(Output,"spool-checks-"+size.x+".json");
                Record("fixture-palette",buttons.Length==(dense?12:6) && initial.Length==0,
                    buttons.Length+" spools, "+initial.Length+" stitches");
                Record("ordinary-number-text",labels.All(t=>t && t.enabled && t.font &&
                    t.canvasRenderer.GetAlpha()>.99f && t.color==(Color)WarmUI.Ink &&
                    !t.GetComponent<Image>() && !t.transform.parent.Find("YarnNumber")) && labels.Select(t=>t.text).SequenceEqual(
                        Enumerable.Range(1,buttons.Length).Select(n=>n.ToString())),
                    "text "+string.Join(",",labels.Select(t=>t?t.text:"missing"))+" / #"+
                    (labels[0]?ColorUtility.ToHtmlStringRGBA(labels[0].color):"none"));
                Record("tray-title",HasText("Yarn colors") && !GameObject.Find("SelectedSpool"),"Yarn colors, no SelectedSpool row");
                if(longSample)
                {
                    var title=GameObject.Find("WeaveTitle").GetComponent<Text>();
                    var progress=GameObject.Find("StitchProgress").GetComponent<Text>();
                    Record("wrapped-long-title",title.text.Length>=30 &&
                        TopPixels(title.rectTransform).yMax<=TopPixels(progress.rectTransform).yMin+.1f &&
                        title.cachedTextGenerator.lineCount>=3 &&
                        title.rectTransform.rect.height+2>=title.fontSize*title.cachedTextGenerator.lineCount*.95f,
                        title.text+"; native title="+TopPixels(title.rectTransform)+"; progress="+TopPixels(progress.rectTransform));
                    yield return Capture("long-title-weave",size);
                }
                int pages=0;
                for(int i=0;i<buttons.Length;i++)
                {
                    var b=buttons[i];
                    if(!Reachable(b.name))
                    {
                        yield return UseVisible("MoreColors");
                        pages++;
                    }
                    yield return UseVisible(b.name);
                    var number=TopPixels(labels[i].rectTransform);
                    var wound=TopPixels(b.transform.Find("Material").GetComponent<RectTransform>());
                    var viewport=TopPixels(GameObject.Find("PaletteViewport").GetComponent<RectTransform>());
                    var rect=TopPixels(b.GetComponent<RectTransform>());
                    var glyphWidth=labels[i].preferredWidth;
                    // RectTransform and native text generators use logical units; the screen rect is physical.
                    bool inside=viewport.Contains(number.center) && rect.Contains(number.center);
                    Record("select-"+(i+1),SelectionMatches(board,i+1) && board.GetFilledIndices().SequenceEqual(initial) &&
                        labels[i].text==(i+1).ToString() && number.center.y>wound.center.y && inside &&
                        glyphWidth<=labels[i].rectTransform.rect.width+1,
                        b.name+" ring, below spool, viewport="+viewport+"; native text bounds="+number+
                        "; text width="+glyphWidth+", stitches="+board.FilledCount);
                }
                if(dense) Record("palette-paged",pages>0,"Next page button clicks="+pages);
                yield return Capture(dense?"dense-spools":"spools",size);
                yield return UseVisible("BackHome");
                yield return UseVisible("TabMy");
                yield return UseVisible("TabLibrary");
                Record("return-tabs",app.Tab==YarnScapes.Core.HomeTab.Library && Reachable("TabDaily"),
                    "Library after Collection; "+initial.Length+" stitches before exit");
            }
        }
    }
}
