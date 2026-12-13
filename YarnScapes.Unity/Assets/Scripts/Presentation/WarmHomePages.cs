using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;
using Kind = YarnScapes.Presentation.WarmLibraryPrimitives.Kind;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        private bool showDailyCalendar;
        private DateTime? chosenDailyDate;
        internal string DisplayedDailyMonth => WarmText.Month(month);
        private static readonly Color32 WarmTint = new Color32(231, 242, 235, 255);
        private static readonly Color32 WarmHeading = new Color32(35, 41, 37, 255);
        private const string DailyExplanation = "daily.explanation";

        private void BuildWarmHome(HomeTab tab)
        {
            var shell = CreateWarmPage(true, out var logical);
            var body = WarmUI.Scroll(shell.Content, tab == HomeTab.Daily ? "DailyScroll" : "CollectionScroll", out pageScroll);
            float x = WarmUI.Padding(logical.x);
            float w = shell.Content.rect.width - 2*x;
            float y = WarmUI.Mast(body, logical.x, logical.y, ShowSettings) + 4;
            y += WarmUI.Title(body, WarmText.Get(tab == HomeTab.Daily ? "page.daily" : "page.collection"),
                logical.x, x, y, w);
            float bottom = tab == HomeTab.Daily
                ? WarmDaily(body, x, y, w)
                : WarmCollection(body, x, y, w, logical.y);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bottom + 16);
            WarmFocus.Begin(body);
        }

        private float WarmDaily(RectTransform body, float x, float y, float w)
        {
            var today = ApprovedWarmCapture.Today;
            var schedule = Repository.Catalog.daily.Where(d => Repository.Find(d.levelId) != null)
                .OrderBy(d => d.LocalDate).ThenBy(d => d.sort).ToArray();
            var entries = schedule.Where(d => d.LocalDate.Year == month.Year && d.LocalDate.Month == month.Month).ToArray();
            bool Available(DailyEntry entry) => entry.LocalDate <= today && Repository.Find(entry.levelId).available;
            var playable = entries.Where(Available).ToArray();
            browseSequence = playable.Select(d => d.levelId).Distinct().ToArray();

            if (schedule.Length == 0 && !showDailyCalendar)
            {
                y += 24;
                var lines = WrapHomeText(WarmText.Get(DailyExplanation), WarmLibraryFonts.BodySize, w-40);
                // Derived from the ladder, not pinned at 22: the body is 17 at 1.25 leading, so
                // a fixed 22 would clip the descent of the second line.
                float lineHeight = Mathf.Ceil(WarmLibraryFonts.BodySize*WarmLibraryFonts.LineSpacing);
                float h = 112 + lines.Length*lineHeight;
                var card = WarmUI.Box(body, "DailyEmpty", x, y, w, h);
                PanelSoftShadow.Elevate(WarmLibraryPrimitives.Paint(card, Kind.Card),.055f,2.5f);
                var open = WarmUI.Box(card, "OpenDailyCalendar", 8, 15, 44, 44);
                var icon = WarmUI.Box(open, "CalendarIcon", 12, 12, 20, 20);
                WarmLibraryPrimitives.Paint(icon,Kind.Calendar);
                WarmUI.Hit(open, () => { showDailyCalendar = true; ShowHome(HomeTab.Daily); });
                WarmUI.Label(card, "DailyStatus", WarmText.Get("daily.noArtwork"), 20,60,w-40,26,WarmLibraryFonts.FeatureSize,WarmHeading,weight:500);
                for (int i=0; i<lines.Length; i++)
                    WarmUI.Label(card, "DailyDescription"+i, lines[i], 20,92+i*lineHeight,w-40,lineHeight,WarmLibraryFonts.BodySize,WarmUI.Muted);
                y += h + 24;
            }
            else
            {
                y += 18;
                var monthBar = WarmUI.Box(body,"CalendarMonth",x,y,w,44);
                var prev = HomeSmallButton(monthBar,"PreviousMonth","‹",0,0,44,44, () => MoveDailyMonth(-1));
                prev.interactable = month.Year > 1 || month.Month > 1;
                var next = HomeSmallButton(monthBar,"NextMonth","›",w-44,0,44,44, () => MoveDailyMonth(1));
                next.interactable = month < new DateTime(9999,12,1);
                WarmUI.Label(monthBar,"CurrentMonth",DisplayedDailyMonth,48,0,w-96,44,WarmLibraryFonts.FeatureSize,WarmHeading,weight:500,
                    align:TextAnchor.MiddleCenter);
                y += 52;
                y += DailyGrid(body, x, y, w, entries, today);
                y += 14;
                var todayItems = playable.Where(e=>e.LocalDate==today).ToArray();
                if (chosenDailyDate.HasValue)
                {
                    var selected = playable.Where(e=>e.LocalDate==chosenDailyDate.Value).ToArray();
                    foreach (var item in selected)
                    {
                        var level = Repository.Find(item.levelId);
                        WarmUI.Button(body, "DailyOpen_"+item.levelId, ArtworkTitle(level), x,y,w,
                            () => OpenLevel(level.levelId), false, true);
                        y += 54;
                    }
                }
                if (todayItems.Length > 0)
                {
                    WarmUI.Button(body,"OpenToday",WarmText.Get("daily.todayArtwork"),x,y,w,
                        () => SelectDailyDate(today,todayItems),true,true);
                    y += 58;
                }
                else
                {
                    string status = entries.Length == 0 ? WarmText.Get("daily.noArtwork") :
                        playable.Length == 0 ? WarmText.Get("daily.noPlayable") : WarmText.Get("daily.chooseDay");
                    WarmUI.Label(body,"DailyStatus",status,x,y,w,30,WarmLibraryFonts.BodySize,WarmUI.Muted);
                    y += 42;
                }
                if (schedule.Length == 0)
                {
                    WarmUI.Button(body,"CloseDailyCalendar",WarmText.Get("daily.closeCalendar"),x,y,w,() => {
                        showDailyCalendar = false; chosenDailyDate = null; ShowHome(HomeTab.Daily);
                    });
                    y += 54;
                }
            }
            WarmUI.Button(body,"BrowseLibrary",WarmText.Get("daily.browseLibrary"),x,y,w,BrowseWarmLibrary,false,true);
            return y+44;
        }

        private void MoveDailyMonth(int change)
        {
            month = month.AddMonths(change);
            chosenDailyDate = null;
            ShowHome(HomeTab.Daily);
        }

        private void SelectDailyDate(DateTime date, DailyEntry[] available)
        {
            if (available.Length == 1) { OpenLevel(available[0].levelId); return; }
            chosenDailyDate = date;
            ShowHome(HomeTab.Daily);
        }

        private float DailyGrid(RectTransform body, float x, float y, float width, DailyEntry[] entries, DateTime today)
        {
            // The grid starts on this culture's first weekday: Sunday in en-US, Monday in de-DE.
            // Hard-coding Sunday silently shifted every date in most of Europe.
            int start = WarmText.ColumnOf(month), days = DateTime.DaysInMonth(month.Year,month.Month);
            int weeks = (start+days+6)/7;
            float cellW = (width-12)/7, cellH = 46;
            float height = 42+weeks*cellH+7;
            var grid = WarmUI.Box(body,"Calendar",x,y,width,height);
            PanelSoftShadow.Elevate(WarmLibraryPrimitives.Paint(grid,Kind.Card),.05f,2.5f);
            var names = WarmText.WeekdayColumns();
            for (int i=0; i<7; i++)
                WarmUI.Label(grid,"Weekday"+i,names[i],6+i*cellW,7,cellW,29,WarmLibraryFonts.CaptionSize,WarmUI.Muted,align:TextAnchor.MiddleCenter);
            for (int day=1; day<=days; day++)
            {
                var date = month.AddDays(day-1);
                var assigned = entries.Where(e => e.LocalDate == date).ToArray();
                var available = assigned.Where(e => date <= today && Repository.Find(e.levelId).available).ToArray();
                bool live = available.Length>0, current = date == today;
                int pos = start+day-1;
                var cell = WarmUI.Box(grid,"DailyDay_"+day,6+pos%7*cellW,42+pos/7*cellH,cellW,cellH);
                if (current || live)
                {
                    var back = WarmUI.Box(cell,"DateHighlight",2,2,cellW-4,cellH-4);
                    WarmUI.Surface(back, current ? WarmUI.Green : WarmTint, WarmLibraryFonts.RadiusSmall);
                }
                string availability = live ? WarmText.Get("daily.play")
                    : assigned.Length>0 ? WarmText.Get(date>today ? "daily.soon" : "daily.locked")
                    : current ? WarmText.Get("daily.today") : "";
                WarmUI.Label(cell,"DayNumber",WarmText.Number(day),0, availability.Length==0 ? 0 : 3,cellW,
                    availability.Length==0 ? cellH : 22,16,current ? (Color32)Color.white : WarmUI.Ink,
                    weight: current || live ? 500 : 400,align:TextAnchor.MiddleCenter);
                if (availability.Length>0)
                    WarmUI.Label(cell,"DayAvailability",availability,0,24,cellW,16,WarmLibraryFonts.CaptionSize,
                        current ? (Color32)Color.white : live ? WarmUI.Green : WarmUI.Muted, align:TextAnchor.MiddleCenter);
                var action = WarmUI.Hit(cell, () => SelectDailyDate(date,available));
                action.interactable = live;
            }
            return height;
        }

        private float WarmCollection(RectTransform body, float x, float y, float width, float viewportHeight)
        {
            var items = Progress.Records.Where(r => r.filledCells>0 && r.completed==myCompleted &&
                Repository.Find(r.levelId)?.available==true).Reverse().Select(r => Repository.Find(r.levelId)).ToArray();
            browseSequence = items.Select(p => p.levelId).ToArray();
            y += 15;
            var tabs = WarmUI.Box(body,"CollectionFilters",x,y,width,49);
            WarmLibraryPrimitives.Paint(tabs,Kind.Segment);
            float tabW = Mathf.Floor((width-11)*32)/64;
            foreach (bool complete in new[]{false,true})
            {
                bool active = complete == myCompleted;
                float tx = complete ? 7+tabW : 4;
                float tw = complete ? width-4-tx : tabW;
                var tab = WarmUI.Box(tabs,complete ? "MyCompleted" : "MyInProgress",tx,2,tw,41);
                if (active)
                {
                    // The selected half is the approved solid green face (4.75:1 against the
                    // cream track), not the 1.15:1 tint the audit measured. The face fills the
                    // pill exactly so no cream edge is left showing under it.
                    var face = WarmUI.Box(tab,"SelectedSurface",0,0,tw,41);
                    WarmLibraryPrimitives.Paint(face,Kind.SegmentActive);
                }
                WarmUI.Label(tab,"Caption",WarmText.Get(complete ? "collection.completed" : "collection.inProgress"),
                    0,0,tw,41,Mathf.RoundToInt(WarmLibraryFonts.SegmentSize),
                    active ? (Color32)Color.white : WarmUI.Muted,weight:active ? 500 : 400,align:TextAnchor.MiddleCenter);
                WarmUI.Hit(tab,() => ChangeCollectionFilter(complete,tabs));
            }
            y += 49+23;
            string count = myCompleted
                ? WarmText.Count("collection.finished.one","collection.finished.other",items.Length)
                : WarmText.Count("collection.ongoing.one","collection.ongoing.other",items.Length);
            WarmUI.Label(body,"summary",count,x,y,width,17,WarmLibraryFonts.CaptionSize,WarmUI.Muted);
            y += 30;
            if (items.Length == 0)
            {
                var message = WarmText.Get(myCompleted ? "collection.emptyFinished" : "collection.emptyInProgress");
                var empty = WarmUI.Box(body,"EmptyCollection",x,y,width,78);
                PanelSoftShadow.Elevate(WarmLibraryPrimitives.Paint(empty,Kind.Card),.05f,2.5f);
                WarmUI.Label(empty,"EmptyMessage",message,15,10,width-30,58,WarmLibraryFonts.BodySize,WarmUI.Muted);
                y += 78;
            }
            for (int i=0; i<items.Length; i++)
            {
                if (i>0) y+=12;
                y+=CollectionCard(body,items[i],x,y,width,viewportHeight);
            }
            y += 17;
            WarmUI.Button(body,"BrowseLibrary",WarmText.Get("collection.browseLibrary"),x,y,width,BrowseWarmLibrary,false,true);
            return y+44;
        }

        private float CollectionCard(RectTransform body, CatalogLevel entry, float x, float y, float width, float vh)
        {
            float matH = Mathf.Floor(Mathf.Clamp(.257f*vh,172,235)*64)/64;
            float innerW = width-32;
            string title = ArtworkTitle(entry);
            var lines = WrapHomeText(title,WarmLibraryFonts.FeatureSize,innerW,500);
            float lineH = Mathf.Round(WarmLibraryFonts.FeatureSize*WarmLibraryFonts.LineSpacing);
            float titleH = lineH*lines.Length;
            float h = 14+matH+14+titleH+9+17+12;
            var card = WarmUI.Box(body,"LevelCard_"+entry.levelId,x,y,width,h);
            PanelSoftShadow.Elevate(WarmLibraryPrimitives.Paint(card,Kind.WideCard),.06f,3f);
            var mat = WarmUI.Box(card,"ArtworkMat",7,7,width-14,matH);
            WarmLibraryPrimitives.Paint(mat,Kind.CardMat);
            var art = WarmUI.Box(mat,"ArtViewport",10,10,mat.rect.width-20,matH-20);
            DrawWarmArtwork(art,ToLibraryPiece(entry),true);
            float ty = 7+matH+14;
            for (int i=0; i<lines.Length; i++)
                WarmUI.Label(card,"PieceTitle"+(i==0?"":i.ToString()),lines[i],16,ty+i*lineH,innerW,lineH,WarmLibraryFonts.FeatureSize,WarmHeading,weight:500);
            float sy = ty+titleH+9;
            float ctaW = myCompleted ? 98 : 84;
            WarmUI.Label(card,"PieceCategory",ArtworkCategory(entry),16,sy-.5f,Mathf.Max(1,innerW-ctaW-10),17,WarmLibraryFonts.CaptionSize,WarmUI.Muted);
            WarmUI.Label(card,"PieceAction",WarmText.Get(myCompleted ? "collection.openPiece" : "collection.continue"),width-16-ctaW,sy-.5f,ctaW-23,17,WarmLibraryFonts.CaptionSize,WarmUI.Green,
                weight:500,align:TextAnchor.MiddleRight);
            var arrow = WarmUI.Box(card,"OpenArrow",width-32,sy+.5f,16,16);
            WarmLibraryPrimitives.Paint(arrow,Kind.Arrow).color=WarmUI.Green;
            WarmUI.Hit(card,() => OpenLevel(entry.levelId));
            return h;
        }

        private void BrowseWarmLibrary() { ShowHome(HomeTab.Library); }

        private static Button HomeSmallButton(RectTransform parent,string name,string text,float x,float y,float w,float h,Action act)
        {
            var rect=WarmUI.Box(parent,name,x,y,w,h);
            WarmUI.Surface(rect,WarmTint,WarmLibraryFonts.RadiusSmall);
            WarmUI.Label(rect,"Caption",text,0,0,w,h,WarmLibraryFonts.FeatureSize,WarmUI.Green,weight:500,align:TextAnchor.MiddleCenter);
            return WarmUI.Hit(rect,act);
        }

        private static string[] WrapHomeText(string value, float size, float width, int weight=400)
        {
            if (string.IsNullOrEmpty(value)) return new[]{""};
            var font=WarmLibraryFonts.PageRubik(weight);
            var settings=new TextGenerationSettings {font=font,fontSize=Mathf.RoundToInt(size*4),scaleFactor=1,
                lineSpacing=WarmLibraryFonts.LineSpacing,richText=false,horizontalOverflow=HorizontalWrapMode.Overflow,
                verticalOverflow=VerticalWrapMode.Overflow,generationExtents=Vector2.one*8192,fontStyle=FontStyle.Normal};
            var generator=new TextGenerator();
            float Advance(string text) => generator.GetPreferredWidth(text,settings)/4f;
            var rows=new System.Collections.Generic.List<string>();
            string line="";
            foreach (string word in value.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate=line.Length==0 ? word : line+" "+word;
                if (Advance(candidate)<=width) { line=candidate; continue; }
                if (line.Length>0) { rows.Add(line); line=""; }
                // CSS overflow-wrap:anywhere stops long titles and unspaced languages from
                // crossing the card. Preserve surrogate pairs and combining marks.
                var letters=StringInfo.GetTextElementEnumerator(word);
                while (letters.MoveNext())
                {
                    string glyph=letters.GetTextElement();
                    if (line.Length>0 && Advance(line+glyph)>width) { rows.Add(line); line=""; }
                    line+=glyph;
                }
            }
            if (line.Length>0) rows.Add(line);
            ((IDisposable)generator).Dispose();
            return rows.Count==0 ? new[]{""} : rows.ToArray();
        }
    }
}
