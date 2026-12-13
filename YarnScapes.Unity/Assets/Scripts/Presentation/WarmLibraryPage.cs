using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Presentation.Blueprint;
using Primitive = YarnScapes.Presentation.WarmLibraryPrimitives.Kind;

namespace YarnScapes.Presentation
{
    public sealed class WarmLibraryPage
    {
        public sealed class Piece
        {
            public string Id, Title;
            public float Progress;
            public bool Completed;
            public bool Available = true;
        }

        public sealed class Bindings
        {
            public string[] Categories;
            public int SelectedCategory;
            public Piece Resume;
            public IReadOnlyList<Piece> Pieces;
            public Action<int> SelectCategory;
            public Action OpenSettings, Continue, ClearFilters;
            public Action<string> OpenPiece;
            public Action<RectTransform, Piece> DrawArtwork;
        }

        private static readonly Color32 Heading = new Color32(35,41,37,255);
        private static readonly Color32 Muted = new Color32(83,98,88,255);
        private static readonly Color32 Accent = new Color32(38,112,77,255);
        private readonly Vector2 viewport;
        private readonly int density;
        private readonly Bindings data;
        private readonly RectTransform body;
        private readonly ScrollRect scroll;
        private readonly float padding, innerWidth;
        private readonly bool compact, wide;

        public static ScrollRect Build(RectTransform content, Vector2 viewport, int density, Bindings data)
        {
            if (!content || data == null) throw new ArgumentNullException();
            var page = new WarmLibraryPage(content, viewport, density, data);
            page.Populate();
            return page.scroll;
        }

        private WarmLibraryPage(RectTransform content, Vector2 viewport, int density, Bindings data)
        {
            this.viewport = viewport;
            this.density = Mathf.Max(1,density);
            this.data = data;
            wide = viewport.x >= 520;
            compact = viewport.y <= 710;
            padding = Unit(Mathf.Clamp(viewport.x * .0462f, 16, 28));
            innerWidth = Mathf.Max(1, content.rect.width - 2*padding);
            var host = Box(content, "LibraryScroll", 0, 0, content.rect.width, content.rect.height);
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            host.offsetMin = host.offsetMax = Vector2.zero;
            var transparent = host.gameObject.AddComponent<Image>();
            transparent.color = Color.clear;
            host.gameObject.AddComponent<RectMask2D>();
            scroll = host.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            body = Box(host, "LibraryBody", 0, 0, content.rect.width, content.rect.height);
            body.anchorMin = Vector2.up;
            body.anchorMax = Vector2.one;
            body.sizeDelta = new Vector2(0,content.rect.height);
            scroll.viewport = host;
            scroll.content = body;
        }

        private void Populate()
        {
            float mastHeight = WarmUI.Mast(body,viewport.x,viewport.y,data.OpenSettings);

            float y = mastHeight+4;
            y += WarmUI.Title(body,WarmText.Get("page.library"),viewport.x,padding,y,innerWidth,"LibraryTitle") + (compact ? 5 : 12);
            var categories = data.Categories ?? Array.Empty<string>();
            bool all = true;
            if (categories.Length > 0)
            {
                string selected = categories[Mathf.Clamp(data.SelectedCategory,0,categories.Length-1)];
                all = selected == "All";
                WarmLibraryControls.Categories(body,new Rect(padding,y,innerWidth,46),categories,selected,
                    id => data.SelectCategory?.Invoke(Array.IndexOf(categories,id)),
                    id => WarmText.Category(id));
                y += 46+15;
            }

            if (all && data.Resume != null) y += Featured(data.Resume,y);
            y += compact ? 14 : 17;
            int count = data.Pieces?.Count ?? 0;
            string countText = WarmText.Count("library.pieces.one","library.pieces.other",count);
            float countWidth = Mathf.Max(54, TextWidth(countText,WarmLibraryFonts.CaptionSize)+2);
            float headingWidth = innerWidth - countWidth - 6;
            string browseText = WarmText.Get("library.browsePieces");
            float sectionHeight = TitleHeight(browseText,WarmLibraryFonts.FeatureSize,headingWidth);
            Label(body,"gallery-heading",browseText,padding,y,headingWidth,sectionHeight,WarmLibraryFonts.FeatureSize,Heading,medium:true,wrap:true);
            Label(body,"PieceCount",countText,padding+innerWidth-countWidth,y,countWidth,sectionHeight,WarmLibraryFonts.CaptionSize,Muted,align:TextAnchor.MiddleRight);
            y += sectionHeight + (compact ? 8 : 10);
            if (count > 0) y = Grid(y);
            else
            {
                Label(body,"EmptyCategory",WarmText.Get("library.noMatch"),padding,y,innerWidth,36,WarmLibraryFonts.BodySize,Muted,wrap:true);
                y += 44;
                if (data.ClearFilters != null)
                {
                    var clear = Box(body,"ClearLibraryFilters",padding,y,Mathf.Min(innerWidth,190),44);
                    var face = Paint(clear,"Surface",Primitive.Primary,0,0,clear.rect.width,46);
                    Click(clear,data.ClearFilters,face.GetComponentInChildren<Image>());
                    Label(clear,"Caption",WarmText.Get("library.showAll"),12,0,clear.rect.width-24,44,16,Color.white,medium:true);
                    WarmUI.TouchPad(clear);
                    y += 46;
                }
            }
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y+16);
            WarmUI.ScrollIndicator(scroll,"LibraryScrollIndicator");
            // Registered last: the traversal reads final rects, and the cards and category tabs
            // must exist before the ring order can be worked out.
            WarmFocus.Begin(body);
        }

        private float Featured(Piece piece, float y)
        {
            float copyWidth = Unit((innerWidth-26) * 1.14f/2.14f);
            float textPad = wide ? 19 : Unit(Mathf.Clamp(viewport.x*.017f,3,14));
            float textW = Mathf.Max(1,copyWidth-2*textPad);
            const float titleSize = WarmLibraryFonts.FeatureSize;
            float titleHeight = TitleHeight(piece.Title,titleSize,textW);
            float stack = 18+3+titleHeight+7+18+10+44;
            float height = Mathf.Max(wide ? 170 : 166, 18 + 2*(wide ? 10 : 7) + stack);
            var hero = Box(body,"FeaturedArtwork",padding,y,innerWidth,height);
            PanelSoftShadow.Elevate(WarmLibraryPrimitives.Paint(hero,Primitive.Hero),.06f,3f);
            float tx = 9+textPad, ty = Unit((height-stack)/2);
            bool started = piece.Progress > 0;
            Label(hero,"resume-heading",WarmText.Get(started ? "library.inProgress" : "library.featured"),tx,ty,textW,18,WarmLibraryFonts.CaptionSize,Muted);
            ty += 21;
            Label(hero,"resume-title",piece.Title,tx,ty,textW,titleHeight,titleSize,Heading,medium:true,wrap:true);
            ty += titleHeight+7;
            string percent = Percent(piece) + "%";
            float percentWidth = Mathf.Ceil(TextWidth(percent,WarmLibraryFonts.CaptionSize));
            float trackWidth = Mathf.Max(0,textW-percentWidth-9);
            ProgressTrack(hero,"ResumeProgress",tx,ty+7,trackWidth,4);
            float fraction = Mathf.Clamp01(piece.Progress);
            if (fraction > 0)
                Paint(hero,"ResumeProgressFill",Primitive.Fill,tx,ty+7,trackWidth*fraction,4);
            Label(hero,"resume-percent",percent,tx+textW-percentWidth,ty,percentWidth,18,WarmLibraryFonts.CaptionSize,Accent,align:TextAnchor.MiddleRight);
            ty += 28;
            var primary = Box(hero,started ? "ContinueLast" : "StartFeatured",tx,ty,textW,44);
            var face = Paint(primary,"Surface",Primitive.Primary,0,0,textW,46);
            Click(primary,data.Continue,face.GetComponentInChildren<Image>());
            Label(primary,"Caption",WarmText.Get(started ? "library.continue" : "library.start"),14,0,textW-54,44,16,Color.white,medium:true);
            WarmUI.TouchPad(primary);
            Paint(primary,"ContinueArrow",Primitive.Arrow,textW-31,13.5f,17,17);
            float artX = 9+copyWidth+8, artW = innerWidth-9-artX;
            var mat = Paint(hero,"FeaturedMat",Primitive.HeroMat,artX,9,artW,height-18);
            Artwork(mat,piece,7);
            return height;
        }

        private float Grid(float y)
        {
            float cardW = Unit((innerWidth-10)/2);
            float matH = Unit(wide ? Mathf.Clamp(viewport.y*.16f,105,160) : Mathf.Clamp(viewport.y*.119f,84,126));
            float textPad = wide ? 11 : 6;
            float textW = cardW - 10 - 2*textPad;
            const float size = WarmLibraryFonts.BodySize;
            for (int i=0; i<data.Pieces.Count; i+=2)
            {
                int columns = Mathf.Min(2,data.Pieces.Count-i);
                float leftTitle = TitleHeight(data.Pieces[i].Title,size,textW);
                float rightTitle = columns==2 ? TitleHeight(data.Pieces[i+1].Title,size,textW) : 0;
                float rowHeight = 10+matH+(wide ? 18 : 13)+Mathf.Max(leftTitle,rightTitle)+4+18;
                for (int col=0; col<columns; col++)
                {
                    var piece = data.Pieces[i+col];
                    var card = Box(body,"LevelCard_"+piece.Id,padding+col*(cardW+10),y,cardW,rowHeight);
                    var cardSurface = WarmLibraryPrimitives.Paint(card,Primitive.Card);
                    PanelSoftShadow.Elevate(cardSurface,.055f,2.5f);
                    Click(card,() => data.OpenPiece?.Invoke(piece.Id),cardSurface);
                    var mat = Paint(card,"ArtworkMat",Primitive.CardMat,5,5,cardW-10,matH);
                    Artwork(mat,piece,5);
                    float labelY = 5+matH+(wide ? 9 : 7);
                    float titleH = col==0 ? leftTitle : rightTitle;
                    Label(card,"PieceTitle",piece.Title,5+textPad,labelY,textW,titleH,size,Heading,medium:true,wrap:true);
                    float statusY = labelY+titleH+4;
                    string status = !piece.Available ? WarmText.Get("library.unavailable")
                        : piece.Completed ? WarmText.Get("library.completed")
                        : piece.Progress > 0 ? WarmText.Format("library.percentWoven",Percent(piece))
                        : WarmText.Get("library.notStarted");
                    bool colored = piece.Available && (piece.Completed || piece.Progress > 0);
                    var symbol = piece.Completed ? Primitive.Complete : colored ? Primitive.Progress : Primitive.Fresh;
                    Paint(card,"StatusIcon",symbol,5+textPad,statusY+2.5f,13,13);
                    Label(card,"PieceStatus",status,5+textPad+18,statusY,textW-18,18,WarmLibraryFonts.CaptionSize,colored ? Accent : Muted);
                }
                y += rowHeight;
                if (i+columns < data.Pieces.Count) y += i == 2 ? 16 : 10;
            }
            return y;
        }

        private void Artwork(RectTransform mat, Piece piece, float inset)
        {
            var image = Box(mat,"ArtViewport",inset,inset,mat.rect.width-2*inset,mat.rect.height-2*inset);
            data.DrawArtwork?.Invoke(image,piece);
        }

        private static float Unit(float n) => Mathf.Floor(n*64+.0001f)/64;
        private static int Percent(Piece piece)
        {
            if (piece.Completed) return 100;
            if (piece.Progress <= 0) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(piece.Progress*100),1,99);
        }

        private void Label(RectTransform parent, string name, string value, float x, float y, float width,
            float height, float size, Color color, bool medium=false, bool wrap=false, TextAnchor align=TextAnchor.MiddleLeft)
        {
            var box = Box(parent,name,x,y,Mathf.Max(1,width)*density,height*density);
            box.localScale = Vector3.one/density;
            var label = box.gameObject.AddComponent<Text>();
            label.font = WarmLibraryFonts.Rubik(medium ? 500 : 400);
            label.fontSize = Mathf.Max(1,Mathf.RoundToInt(size*density));
            label.text = value ?? string.Empty;
            label.color = color;
            label.alignment = align;
            label.supportRichText = false;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
        }

        private float TitleHeight(string value, float size, float width) =>
            WarmLibraryFonts.WrappedHeight(value,WarmLibraryFonts.Rubik(500),size,width,density);

        private float TextWidth(string text, float size)
        {
            var font = WarmLibraryFonts.Rubik(400);
            int physical = Mathf.Max(1,Mathf.RoundToInt(size*density));
            font.RequestCharactersInTexture(text,physical,FontStyle.Normal);
            float width = 0;
            foreach (char ch in text)
                if (font.GetCharacterInfo(ch,out var info,physical,FontStyle.Normal)) width += info.advance*size/physical;
            return Mathf.Max(0,width);
        }

        private static RectTransform Paint(RectTransform parent, string name, Primitive kind, float x, float y, float w, float h)
        {
            var rect = Box(parent,name,x,y,w,h);
            WarmLibraryPrimitives.Paint(rect,kind);
            return rect;
        }

        // The baked track is 1.31:1 against white: the unfilled part of the bar was effectively
        // invisible. A darker rail behind the trough defines the bar without changing its size.
        internal static RectTransform ProgressTrack(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rail = Box(parent,name+"Rail",x-1,y-1,w+2,h+2);
            WarmLibraryPrimitives.Paint(rail,Primitive.Track).color = WarmLibraryPrimitives.TrackRail;
            var rect = Box(parent,name,x,y,w,h);
            WarmLibraryPrimitives.Paint(rect,Primitive.Track);
            return rect;
        }

        private static void Click(RectTransform rect, Action callback, Graphic feedback)
        {
            var target = rect.GetComponent<Image>();
            if (!target) { target = rect.gameObject.AddComponent<Image>(); target.color = Color.clear; }
            target.raycastTarget = true;
            // Shares the one press palette. This used to hand-roll .86/.9/.87 and .9/.92/.9, so a
            // library card disabled to a different grey than the same button on another page.
            var button = WarmUI.Prepare(rect.gameObject.AddComponent<Button>(), feedback ? feedback : target);
            WarmUI.TouchPad(rect);
            if (callback!=null) button.onClick.AddListener(()=>callback());
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(Mathf.Max(0,w),Mathf.Max(0,h));
            return rect;
        }
    }
}
