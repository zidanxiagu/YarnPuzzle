using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        private DateTime? chosenDailyDate;
        internal string DisplayedDailyMonth => month.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        private void BuildWarmHome(HomeTab tab)
        {
            var shell = CreateWarmPage(true, out _);
            bool daily = tab == HomeTab.Daily;
            var body = WarmUI.Scroll(shell.Content, daily ? "DailyScroll" : "CollectionScroll", out pageScroll);
            float width = shell.Content.rect.width;
            float x = Mathf.Clamp(width * .041f, 16, 24);
            float w = width - 2*x;
            B2UI.Header(body, width, ShowSettings);
            B2UI.Text(body, "PageTitle", daily ? "Daily" : "Collection", x+2,72,w-4,36,
                w < 275 ? 25 : 29,700,"#25372D",TextAnchor.MiddleLeft,-1);
            float bottom = daily ? WarmDaily(body, x, 124, w) : WarmCollection(body, x, 124, w);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bottom+11);
        }

        private static void HomeAction(RectTransform parent, string id, string caption, float x, float y,
            float width, float height, Action open)
        {
            var button = WarmUI.Box(parent,id,x,y,width,Mathf.Max(44,height));
            var face = B2UI.Skin(button,"Face","action",0,0,width,height);
            const float gap = 11;
            float arrow = height < 44 ? 18 : 19;
            float size = 15.5f;
            float space = width - 32 - gap - arrow;
            float advance = B2UI.Measure(caption,size,500);
            if (advance > space)
            {
                size = Mathf.Max(12, size*space/advance);
                advance = B2UI.Measure(caption,size,500);
            }
            float start = (width-advance-gap-arrow)*.5f;
            B2UI.Text(button,"Caption",caption,start,height < 44 ? -.5f : 0,advance,height,size,500,"#FFFFFF",TextAnchor.MiddleCenter);
            B2UI.Skin(button,"ArrowIcon","arrow",start+advance+gap,(height-arrow)*.5f,arrow,arrow);
            WarmUI.Hit(button,open,face);
        }

        private float HomeEmpty(RectTransform body, float x, float y, float w, bool daily)
        {
            var empty = WarmUI.Box(body,daily ? "DailyEmpty" : "EmptyCollection",x,y,w,238);
            B2UI.Skin(empty,"YarnBall","emptyart",(w-78)/2,0,78,78);
            string title = daily ? "No artwork scheduled" : myCompleted ? "No finished pieces yet" : "No work in progress";
            B2UI.Text(empty,daily ? "DailyStatus" : "EmptyMessage",title,0,95,w,24,19,700,
                "#25372D",TextAnchor.MiddleCenter,-.55f);
            B2UI.Text(empty,"Invitation","Pick a pattern from the library",0,127,w,22,16,400,"#546657",TextAnchor.MiddleCenter);
            B2UI.Text(empty,"InvitationEnd","to start stitching.",0,149,w,22,16,400,"#546657",TextAnchor.MiddleCenter);
            HomeAction(empty,"BrowseLibrary","Browse library",(w-213)/2,192,213,46,BrowseWarmLibrary);
            return y+238;
        }

        private float WarmDaily(RectTransform body, float x, float y, float w)
        {
            var today = ApprovedWarmCapture.Today;
            var entries = Repository.Catalog.daily.Where(d => Repository.Find(d.levelId) != null &&
                    d.LocalDate.Year == month.Year && d.LocalDate.Month == month.Month)
                .OrderBy(d => d.LocalDate).ThenBy(d => d.sort).ToArray();
            var playable = entries.Where(d => d.LocalDate <= today && Repository.Find(d.levelId).available).ToArray();
            browseSequence = playable.Select(d => d.levelId).Distinct().ToArray();
            y += DailyGrid(body,x,y,w,entries,today)+32;
            if (entries.Length == 0) return HomeEmpty(body,x,y,w,true);

            if (chosenDailyDate.HasValue)
            {
                foreach (var item in playable.Where(e => e.LocalDate == chosenDailyDate.Value))
                {
                    var level = Repository.Find(item.levelId);
                    HomeAction(body,"DailyOpen_"+item.levelId,ArtworkTitle(level),x,y,w,46,() => OpenLevel(level.levelId));
                    y += 58;
                }
            }
            else
            {
                var todayItems = playable.Where(e => e.LocalDate == today).ToArray();
                if (todayItems.Length > 0)
                {
                    HomeAction(body,"OpenToday","Today's artwork",x,y,w,46,() => SelectDailyDate(today,todayItems));
                    y += 58;
                }
                else
                {
                    string status = playable.Length == 0 ? "No playable artwork this month" : "Choose a marked day to stitch";
                    B2UI.Text(body,"DailyStatus",status,x,y,w,30,16,500,"#546657",TextAnchor.MiddleCenter);
                    y += 42;
                }
            }
            HomeAction(body,"BrowseLibrary","Browse library",x+(w-213)/2,y,213,46,BrowseWarmLibrary);
            return y+46;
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
            int start = (int)month.DayOfWeek, days = DateTime.DaysInMonth(month.Year,month.Month);
            int weeks = (start+days+6)/7;
            float cellW = (width-30)/7;
            float height = 95+weeks*44;
            var grid = WarmUI.Box(body,"Calendar",x,y,width,height);
            B2UI.Skin(grid,"Card","calendar",0,0,width,height);
            var bar = WarmUI.Box(grid,"CalendarMonth",0,9,width,44);
            var prev = WarmUI.Box(bar,"PreviousMonth",9.5f,0,44,44);
            var next = WarmUI.Box(bar,"NextMonth",width-53.5f,0,44,44);
            var left = B2UI.Skin(prev,"LeftIcon","left",12.5f,12.5f,19,19);
            var right = B2UI.Skin(next,"RightIcon","right",12.5f,12.5f,19,19);
            WarmUI.Hit(prev,() => MoveDailyMonth(-1),left).interactable = month > DateTime.MinValue;
            WarmUI.Hit(next,() => MoveDailyMonth(1),right).interactable = month < new DateTime(9999,12,1);
            B2UI.Text(bar,"CurrentMonth",DisplayedDailyMonth,50,0,width-100,44,width < 275 ? 16 : 19,700,
                "#222E27",TextAnchor.MiddleCenter,-.55f);
            const string initials = "SMTWTFS";
            for (int i=0; i<7; i++)
                B2UI.Text(grid,"Weekday"+i,initials[i].ToString(),15+i*cellW,61,cellW,16,13,500,"#6B7D70",TextAnchor.MiddleCenter);
            for (int day=1; day<=days; day++)
            {
                var date = month.AddDays(day-1);
                var assigned = entries.Where(e => e.LocalDate == date).ToArray();
                var available = assigned.Where(e => date <= today && Repository.Find(e.levelId).available).ToArray();
                bool live = available.Length > 0, current = date == today, selected = date == chosenDailyDate;
                int pos = start+day-1;
                var cell = WarmUI.Box(grid,"DailyDay_"+day,15+pos%7*cellW,84+pos/7*44,cellW,44);
                if (current || live)
                {
                    float diameter = Mathf.Min(36,cellW-1);
                    B2UI.Panel(cell,"DateHighlight",(cellW-diameter)/2,(44-diameter)/2,diameter,diameter,
                        current ? "#26704D" : "#E3F2E7",18,selected ? "#26704D" : null);
                }
                B2UI.Text(cell,"DayNumber",day.ToString(),0,assigned.Length == 0 ? 0 : -6,cellW,44,15,
                    current ? 700 : live ? 500 : 400,current ? "#FFFFFF" : "#53665A",TextAnchor.MiddleCenter);
                if (assigned.Length > 0)
                    B2UI.Text(cell,"DayAvailability",live ? "Play" : date > today ? "Soon" : "Locked",0,23,cellW,13,
                        live ? 10 : 9,500,current ? "#FFFFFF" : live ? "#26704D" : "#6B7D70",TextAnchor.MiddleCenter);
                if (live) WarmUI.Hit(cell,() => SelectDailyDate(date,available));
            }
            return height;
        }

        private float WarmCollection(RectTransform body, float x, float y, float width)
        {
            var records = Progress.Records.Where(r => r.filledCells>0 && Repository.Find(r.levelId)?.available==true)
                .Reverse().ToArray();
            int completed = records.Count(r => r.completed);
            int total = Repository.Catalog.levels.Count(e => e.available);
            var items = records.Where(r => r.completed == myCompleted).Select(r => Repository.Find(r.levelId)).ToArray();
            browseSequence = items.Select(p => p.levelId).ToArray();
            B2UI.Text(body,"summary",completed+" / "+total+" collected",x+2,72,width-4,36,
                width < 300 ? 12 : 13.5f,500,"#53665C",TextAnchor.MiddleRight);

            var filters = B2UI.Panel(body,"CollectionFilters",x,y,width,47,"#E5EAE0",14);
            float tabW = (width-8)/2;
            CollectionFilter(filters,true,completed,4,tabW);
            CollectionFilter(filters,false,records.Length-completed,4+tabW,tabW);
            y += 62;
            if (items.Length == 0) return HomeEmpty(body,x,y+30,width,false);

            foreach (var entry in items)
            {
                y += CollectionCard(body,entry,x,y,width)+15;
            }
            y -= 15;
            if (myCompleted) y = CollectionSet(body,x,y,width);
            return y;
        }

        private void CollectionFilter(RectTransform filters, bool completed, int count, float x, float w)
        {
            bool active = completed == myCompleted;
            var tab = WarmUI.Box(filters,completed ? "MyCompleted" : "MyInProgress",x,1,w,45);
            if (active)
            {
                B2UI.Panel(tab,"TabShadow",0,4.5f,w,39,"#143E2E18",11);
                B2UI.Panel(tab,"SelectedSurface",0,3,w,39,"#26704D",11);
            }
            string title = completed ? "Completed" : "In progress";
            string ink = active ? "#FFFFFF" : "#526355";
            float size = w < 138 ? 13 : 14.5f;
            float advance = B2UI.Measure(title,size,500);
            float badge = Mathf.Max(19, B2UI.Measure(count.ToString(),12,500)+5);
            float labelX = (w-advance-7-badge)/2;
            B2UI.Text(tab,"Caption",title,labelX,0,advance,45,size,500,ink,TextAnchor.MiddleCenter);
            var number = B2UI.Panel(tab,"Count",labelX+advance+7,13,badge,19,active ? "#FFFFFF2D" : "#FFFFFF99",8);
            B2UI.Text(number,"Value",count.ToString(),0,0,badge,19,12,500,ink,TextAnchor.MiddleCenter);
            WarmUI.Hit(tab,() => ChangeCollectionFilter(completed,filters));
        }

        private float CollectionCard(RectTransform body, CatalogLevel entry, float x, float y, float width)
        {
            const float h = 285;
            var card = WarmUI.Box(body,"LevelCard_"+entry.levelId,x,y,width,h);
            B2UI.Skin(card,"Card","finished",0,0,width,h);
            if (!myCompleted) B2UI.Panel(card,"ArtworkMat",8,8,width-16,207,"#F6F6F2",14);
            // Finished artwork sits directly on the card, with the same neutral surface as the caption.
            float artSize = Mathf.Min(width-24,myCompleted ? 222 : 216);
            var art = WarmUI.Box(card,"ArtViewport",(width-artSize)/2,(224-artSize)/2,artSize,artSize);
            var piece = ToLibraryPiece(entry);
            DrawWarmArtwork(art,piece);
            var preview = art.GetComponentInChildren<KnitGalleryPreview>();
            if (preview && preview.ArtworkImage)
                B2GameShadow.Add(art,preview.ArtworkImage.texture,5,.145f);
            string title = ArtworkTitle(entry);
            float titleSize = Mathf.Min(19,19*(width-84)/Mathf.Max(1,B2UI.Measure(title,19,700,-.55f)));
            B2UI.Text(card,"PieceTitle",title,18,227,width-84,24,titleSize,700,"#25372D",TextAnchor.MiddleLeft,-.55f);
            var save = Progress.Get(entry.levelId);
            int stitches = save.totalCells > 0 ? save.totalCells : entry.paintableCells;
            string progress = myCompleted ? stitches.ToString() : $"{save.filledCells} / {stitches}";
            string colors = B2UI.ColorCount(piece.Chart?.palette.Length ?? entry.paletteCount);
            B2UI.Text(card,"PieceCategory",$"{colors}  ·  {progress} stitches",18,254,width-78,17,
                width < 300 ? 12 : 13.5f,400,"#58695E");
            B2UI.Skin(card,"OpenArrow","right",width-46,239,20,20);
            WarmUI.Hit(card,() => OpenLevel(entry.levelId));
            return h;
        }

        // The first curated set references the same catalog entries and saves as the library.
        private static readonly string[] DayOutIds = { "level_90000003", "level_90000006", "level_90000012" };
        private static readonly string[] DayOutCaptions = { "Camera", "Sunflower", "Cottage" };

        private float CollectionSet(RectTransform body, float x, float y, float width)
        {
            var members = DayOutIds.Select(Repository.Find).ToArray();
            if (members.Any(m => m?.available != true)) return y;
            int count = members.Count(m => Progress.Get(m.levelId)?.completed == true);
            bool complete = count == members.Length;
            B2UI.Text(body,"SetHeading",complete ? "Set complete" : "Finish the set",x+2,y+17,width-4,24,19,700,
                "#25372D",TextAnchor.MiddleLeft,-.55f);
            y += 51;
            var set = WarmUI.Box(body,"DayOut",x,y,width,239);
            B2UI.Skin(set,"Card","setbox",0,0,width,239);
            B2UI.Text(set,"SetTitle","A Day Out",15,15,width-130,20,16,500,"#25372D");
            B2UI.Text(set,"SetProgress",count+" / "+members.Length,width-61,15,46,20,14,500,"#3A664E",TextAnchor.MiddleRight);
            float slotWidth = (width-48)/3;
            for (int i=0;i<members.Length;i++)
            {
                B2UI.Panel(set,"Step"+i,width-115+22*i,22,18,6,i<count ? "#337D53" : "#DAE7D8",3);
                CollectionSetSlot(set,members[i],DayOutCaptions[i],15+(slotWidth+9)*i,slotWidth);
            }
            if (complete)
                HomeAction(set,"BrowseLibrary","Browse library",15,179,width-30,43,BrowseWarmLibrary);
            else
            {
                var next = members.FirstOrDefault(m => Progress.Get(m.levelId) is LevelProgressRecord r && !r.completed && r.filledCells>0)
                    ?? members.First(m => Progress.Get(m.levelId)?.completed != true);
                bool started = Progress.Get(next.levelId)?.filledCells > 0;
                HomeAction(set,"ContinueSet",(started ? "Continue " : "Start ")+ArtworkTitle(next),
                    15,179,width-30,43,() => OpenLevel(next.levelId));
            }
            return y+239;
        }

        private void CollectionSetSlot(RectTransform set, CatalogLevel entry, string caption, float x, float w)
        {
            var item = WarmUI.Box(set,"SetItem_"+entry.levelId,x,47,w,116);
            var piece = ToLibraryPiece(entry);
            if (piece.Completed) B2UI.Panel(item,"Mat",0,0,w,94,"#FFFFFF",13,"#DEDFD4");
            else B2UI.Skin(item,"Mat","item",0,0,w,94);
            float size = Mathf.Min(84,w-2);
            var art = WarmUI.Box(item,"ArtViewport",(w-size)/2,(94-size)/2,size,size);
            DrawWarmArtwork(art,piece);
            var preview = art.GetComponentInChildren<KnitGalleryPreview>();
            if (preview && preview.ArtworkImage)
                preview.ArtworkImage.gameObject.AddComponent<CollectionArtSnap>();
            if (piece.Completed)
            {
                var check = B2UI.Panel(item,"Completed",w-19,76,19,19,"#FFFFFF",10);
                B2UI.Skin(check,"Check","check",0,0,19,19);
            }
            else if (piece.Progress>0)
            {
                int percent = Mathf.Clamp(Mathf.RoundToInt(piece.Progress*100),1,99);
                var badge = B2UI.Panel(item,"Stitched",w-33,75,33,20,"#E0F0E3",7);
                B2UI.Text(badge,"Percent",percent+"%",0,0,33,20,11,500,"#287351",TextAnchor.MiddleCenter);
            }
            B2UI.Text(item,"Caption",caption,0,100,w,16,w<68 ? 11 : 13,500,"#25372D",TextAnchor.MiddleCenter);
            WarmUI.Hit(item,() => OpenLevel(entry.levelId));
        }

        private void BrowseWarmLibrary() { ShowHome(HomeTab.Library); }
    }
}
