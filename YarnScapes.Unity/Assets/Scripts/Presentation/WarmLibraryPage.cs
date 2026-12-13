using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;
using static YarnScapes.Presentation.B2UI;
using static YarnScapes.Presentation.WarmUI;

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
            public LevelDefinition Chart;
            public int Filled, Total;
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
            public Action<RectTransform, Piece> DrawArtwork, DrawFinished;
        }

        private const string InkColor = "#25372d", Sub = "#58695e", DarkGreen = "#236e4b";
        private const TextAnchor Center = TextAnchor.MiddleCenter;
        private const float CategoryTop = 73, CategoryHeight = 46;
        private const float ImageHeight = 124, CardHeight = ImageHeight+54;
        private readonly Bindings data;
        private readonly RectTransform body;
        private readonly B2LibraryScroll scroll;
        private readonly float width, inner;
        private readonly string[] categories;
        private readonly int selected;

        public static ScrollRect Build(RectTransform content, Vector2 viewport, int density, Bindings data)
        {
            if (!content || data == null) throw new ArgumentNullException();
            var page = new WarmLibraryPage(content, data);
            page.Populate();
            return page.scroll;
        }

        private WarmLibraryPage(RectTransform content, Bindings bindings)
        {
            data = bindings;
            width = content.rect.width;
            inner = width - 32;
            categories = data.Categories ?? Array.Empty<string>();
            selected = Mathf.Clamp(data.SelectedCategory,0,Math.Max(0,categories.Length-1));
            Header(content,width,data.OpenSettings);
            Categories(content);

            // Keep the category strip stationary as the player browses and resumes a piece.
            float feedTop = CategoryTop + (categories.Length>0 ? CategoryHeight+7 : 0);
            scroll = ScrollHost(content,"LibraryScroll",feedTop,Mathf.Max(1,content.rect.height-feedTop),false);
            body = Box(scroll.viewport,"LibraryBody",0,0,width,scroll.viewport.rect.height);
            scroll.content = body;
        }

        private B2LibraryScroll ScrollHost(RectTransform parent,string name,float y,float h,bool horizontal)
        {
            var host = Box(parent,name,0,y,width,h);
            host.gameObject.AddComponent<Image>().color = Color.clear;
            host.gameObject.AddComponent<RectMask2D>();
            var scroller = host.gameObject.AddComponent<B2LibraryScroll>();
            scroller.horizontal = horizontal;
            scroller.vertical = !horizontal;
            scroller.inertia = !horizontal;
            scroller.movementType = ScrollRect.MovementType.Clamped;
            scroller.scrollSensitivity = 28;
            scroller.viewport = host;
            scroller.Step = step => {
                int target = Mathf.Clamp(selected+step,0,categories.Length-1);
                if (target != selected) data.SelectCategory?.Invoke(target);
            };
            return scroller;
        }

        private static string Caption(string category) => category == "Animal" ? "Animals" : category;

        private void Categories(RectTransform parent)
        {
            if (categories.Length == 0) return;
            var strip = ScrollHost(parent,"CategoryScroll",CategoryTop,CategoryHeight,true);
            var list = Box(strip.viewport,"Categories",0,0,width,CategoryHeight);
            strip.content = list;
            float x = 16, focus = 0;
            for (int i=0; i<categories.Length; i++)
            {
                int index = i;
                string id = categories[i];
                bool isOn = i == selected, all = id == "All";
                float w = (all ? 48 : 28)+Measure(Caption(id),14,500,-.08f);
                var hit = Box(list,"Category_"+id,x,0,w,CategoryHeight);
                var face = Skin(hit,"Surface",isOn ? "chipOn" : "chip",0,6,w,34);
                if (all) Skin(hit,"AllIcon","all",13,15.5f,15,15).color = isOn ? Color.white : C("#3e5547");
                Text(hit,"Caption",Caption(id),all ? 20 : 0,all ? .5f : -.5f,w-(all ? 20 : 0),CategoryHeight,14,500,
                    isOn ? "#ffffff" : "#3e5547",Center,-.08f);
                Hit(hit,()=>data.SelectCategory?.Invoke(index),face);
                if (isOn) focus = x + w*.5f - width*.5f;
                x += w+7;
            }
            list.sizeDelta = new Vector2(x+9,CategoryHeight);
            float max = Mathf.Max(0,list.rect.width-width);
            strip.RestingX = focus < 14 ? 0 : -Mathf.Min(max,Mathf.Round(focus));
            list.anchoredPosition = new Vector2(strip.RestingX,0);
            var left = Skin(parent,"LeftEdge","fadeL",0,CategoryTop,width*.06f,CategoryHeight);
            var right = Skin(parent,"RightEdge","fadeR",width*.92f,CategoryTop,width*.08f,CategoryHeight);
            void Edges(Vector2 unused)
            {
                left.enabled = -list.anchoredPosition.x >= 6;
                right.enabled = max+list.anchoredPosition.x > 6;
            }
            Edges(Vector2.zero);
            strip.onValueChanged.AddListener(Edges);
        }

        private void Populate()
        {
            var pieces = data.Pieces ?? Array.Empty<Piece>();
            Piece featured = data.Resume;
            float y = 0;
            if (featured != null)
            {
                bool solo = pieces.Count == 1 && featured.Progress <= 0;
                y += Featured(featured,y,solo,true) + 14;
            }
            var rest = pieces.Where(p=>p.Id != featured?.Id).ToArray();
            if (pieces.Count == 0)
            {
                Text(body,"EmptyCategory","No artwork matches these filters",16,25,inner,30,16,500,Sub,Center);
                if (data.ClearFilters != null)
                    ActionButton(body,"ClearLibraryFilters","Show all artwork",width*.5f-102,70,204,46,data.ClearFilters);
                y = 132;
            }
            else if (featured != null && pieces.Count <= 2)
            {
                if (rest.Length == 1) y += Featured(rest[0],y,false,false)+14;
                string name = categories.Length > 0 ? Caption(categories[selected]) : "Library";
                string hint = pieces.Count+(pieces.Count==1 ? " pattern in " : " patterns in ")+name;
                Text(body,"PieceCount",hint,16,y+4,inner,17.5f,14,400,Sub,Center);
                y += 25;
            }
            else
            {
                int columns = width >= 540 ? 3 : 2;
                float cardWidth = (inner-11*(columns-1))/columns;
                for (int i=0;i<rest.Length;i++)
                {
                    Card(rest[i],16 + (i%columns)*(cardWidth+11),y,cardWidth);
                    if ((i+1)%columns == 0 || i+1 == rest.Length) y += CardHeight+12;
                }
            }
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(y+2,scroll.viewport.rect.height));
        }

        private float Featured(Piece piece, float y, bool solo, bool primary)
        {
            bool resume = piece.Progress > 0 || piece.Completed;
            float h = solo ? 350 : 253;
            var hero = Box(body,primary ? "FeaturedArtwork" : "AdditionalArtwork",16,y,inner,h);
            Skin(hero,"Surface",resume ? "repeat" : solo ? "single" : "intro",0,0,inner,h);
            // Scale the two facing subjects as a pair on narrow phones.
            float scale = Mathf.Min(1,inner/358);
            var spread = Box(hero,"Spread",(inner-358*scale)*.5f,(h-h*scale)*.5f,358,h);
            spread.localScale = Vector3.one*scale;
            Action open = primary ? data.Continue : () => data.OpenPiece?.Invoke(piece.Id);
            string id = resume ? "ContinueLast" : "StartFeatured";
            if (!primary) id += "_"+piece.Id;
            if (resume) Resume(spread,piece,id,open);
            else Intro(spread,piece,solo,id,open);
            return h;
        }

        private void Intro(RectTransform hero,Piece piece,bool solo,string id,Action open)
        {
            int extra = solo ? 5 : 0;
            float top = solo ? 65 : 41;
            Text(hero,"resume-title",piece.Title,20+extra*.6f,16+extra,218,24,20,700,InkColor,TextAnchor.MiddleLeft,-.55f);
            Skin(hero,"Eye","eye",267-extra*.6f,20+extra,16,16);
            Text(hero,"Preview","Preview",288-extra*.6f,16+extra,52,24,13,500,"#766344");
            var pair = Box(hero,"PreviewPair",17,top,324,solo ? 194 : 142);
            bool kitten = piece.Id=="level_90000001";
            if (piece.Chart != null)
            {
                var preview = Box(pair,"PatternChart",0,solo ? 31 : 5,134,134);
                var p = preview.gameObject.AddComponent<B2LibraryChart>().Prepare(piece.Chart);
                var first = piece.Chart.palette[0];
                var tag = Panel(preview,"Patch",134*p.x-11,134*p.y-11,22,22,"#ffffff",11,
                    kitten ? "#d45a13" : Hex(first),2);
                Text(tag,"Number","1",0,0,22,22,13,700,kitten ? "#a84009" : "#663416",Center);
                Text(hero,"ColorCount",ColorCount(piece.Chart.palette.Length),17,solo ? 293 : 199,134,24,16,500,Sub,Center);
            }
            Skin(pair,"PatternArrow","curve",125,solo ? 80 : 52,50,34);
            bool small = !solo && !kitten;
            float size = small ? 142 : 161;
            var art = Box(pair,"ArtViewport",324-size-(small ? 6 : 0),solo ? 12 : small ? 1 : -10,size,size);
            (data.DrawFinished ?? data.DrawArtwork)?.Invoke(art,piece);
            Skin(pair,"Spark","star1",307,pair.rect.height-(small ? 54 : 48),17,18);
            Skin(pair,"Glimmer","star2",162,pair.rect.height-36,11,12);
            ArtworkShadow(art,.145f);
            ActionButton(hero,id,"Start stitching",169,solo ? 281 : 187,171,46,open);
        }

        private static string Hex(RgbaColor c) => "#"+ColorUtility.ToHtmlStringRGB(new Color(c.r,c.g,c.b));

        private void Resume(RectTransform hero,Piece piece,string id,Action open)
        {
            string percent = Percent(piece)+"%";
            string state = piece.Completed ? "Completed" : "In progress";
            float stateWidth = Measure(state,14,500);
            Text(hero,"resume-heading",state,21,37.5f,stateWidth,20,14,500,DarkGreen);
            if (piece.Chart != null)
            {
                Text(hero,"Separator","\u00b7",21+stateWidth,37.5f,14,20,14,400,Sub,Center);
                Text(hero,"ColorCount",ColorCount(piece.Chart.palette.Length),35+stateWidth,37.5f,150-stateWidth,20,14,400,Sub);
            }
            float heading = Mathf.Min(23,150*23f/Mathf.Max(1,Measure(piece.Title,23,700)));
            Text(hero,"resume-title",piece.Title,21,62,150,32,heading,700,InkColor,TextAnchor.MiddleLeft,-.55f);
            float track = 150 - 9 - Mathf.Max(37,Measure(percent,15,500));
            Panel(hero,"ResumeProgress",21,116,track,7,"#d5e3d4",3.5f);
            Panel(hero,"ResumeProgressFill",21,116,track*piece.Progress,7,DarkGreen,3.5f);
            Text(hero,"resume-percent",percent,21+track+9,109,45,19,15,500,"#286e4a");
            Text(hero,"Stitches",piece.Filled+" / "+piece.Total+" stitches",21,133,170,17,13.5f,400,Sub);
            ActionButton(hero,id,piece.Completed ? "View piece" : "Continue",21,172,144,44,open);
            var art = Box(hero,"ArtViewport",165,35,183,183);
            data.DrawArtwork?.Invoke(art,piece);
            ArtworkShadow(art,.10f);
        }

        private static void ArtworkShadow(RectTransform art,float opacity)
        {
            var preview = art.GetComponentInChildren<KnitGalleryPreview>();
            if (preview && preview.ArtworkImage)
                B2GameShadow.Add(art,preview.ArtworkImage.texture,4,opacity);
        }

        private static void ActionButton(RectTransform parent,string id,string label,float x,float y,float w,float h,Action action)
        {
            var button = Box(parent,id,x,y,w,h);
            var face = Skin(button,"Surface","action",0,0,w,h);
            float labelW = Measure(label,15.5f,500);
            float left = (w-labelW-29)*.5f;
            Text(button,"Caption",label,left,0,labelW,h,15.5f,500,"#ffffff",Center);
            Skin(button,"ContinueArrow","arrow",left+labelW+11,(h-18)*.5f,18,18);
            Hit(button,action,face);
        }

        private void Card(Piece piece,float x,float y,float w)
        {
            var card = Box(body,"LevelCard_"+piece.Id,x,y,w,CardHeight);
            var face = Skin(card,"Surface","mini",0,0,w,CardHeight);
            Hit(card,()=>data.OpenPiece?.Invoke(piece.Id),face);
            float artSize = Mathf.Min(w-12,ImageHeight-(piece.Id=="level_90000008" ? 13 : 10));
            // Pixel-snap the image independently of the fractional grid column.
            float density = card.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            float artX = Mathf.Round((x+(w-artSize)*.5f)*density)/density - x;
            var art = Box(card,"ArtViewport",artX,Mathf.Round((ImageHeight-artSize)*.5f+1),artSize,artSize);
            data.DrawArtwork?.Invoke(art,piece);
            float titleSize = piece.Id=="level_90000005" ? 15 : 15.5f;
            titleSize = Mathf.Min(titleSize,titleSize*(w-12)/Mathf.Max(1,Measure(piece.Title,titleSize,500)));
            Text(card,"PieceTitle",piece.Title,4,ImageHeight,w-8,20,titleSize,500,InkColor,Center,-.3f);
            const float statusY = ImageHeight+25;
            if (!piece.Available || piece.Chart == null)
            {
                Text(card,"PieceStatus","Unavailable",0,statusY,w,17,12.5f,400,Sub,Center);
                return;
            }

            string caption = ColorCount(piece.Chart.palette.Length);
            if (piece.Progress > 0 || piece.Completed)
            {
                string status = piece.Completed ? "Completed" : Percent(piece)+"%";
                const float gap = 10, iconSpace = 20;
                float textWidth = Measure(caption,12.5f)+Measure(status,12.5f,500);
                float size = 12.5f*Mathf.Min(1,(w-12-gap-iconSpace)/textWidth);
                float countWidth = Measure(caption,size);
                float statusWidth = Measure(status,size,500);
                float start = (w-countWidth-gap-iconSpace-statusWidth)*.5f;
                Text(card,"PieceStatus",caption,start,statusY,countWidth,17,size,400,Sub);
                float left = start+countWidth+gap;
                if (piece.Completed) Skin(card,"StatusIcon","check",left,statusY+.5f,16,16);
                else
                {
                    Skin(card,"ProgressTrack","ring",left,statusY+.5f,16,16).color = C("#B8CFC3");
                    var arc = Skin(card,"StatusIcon","ring",left,statusY+.5f,16,16);
                    arc.color = C("#286E4A");
                    arc.type = Image.Type.Filled;
                    arc.fillMethod = Image.FillMethod.Radial360;
                    arc.fillOrigin = (int)Image.Origin360.Top;
                    arc.fillAmount = piece.Progress;
                }
                Text(card,"PieceProgress",status,left+iconSpace,statusY,statusWidth,17,size,500,"#286e4a");
                return;
            }
            Text(card,"PieceStatus",caption,0,statusY,w,17,12.5f,400,Sub,Center);
        }

        private static int Percent(Piece piece)
        {
            if (piece.Completed) return 100;
            if (piece.Progress <= 0) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(piece.Progress*100),1,99);
        }
    }
}
