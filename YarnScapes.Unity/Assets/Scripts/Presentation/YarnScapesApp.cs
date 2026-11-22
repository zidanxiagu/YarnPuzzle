using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using U = YarnScapes.Presentation.FrameworkUI;

namespace YarnScapes.Presentation
{
    // Home state survives gameplay; only one gameplay session can exist at a time.
    public sealed class YarnScapesApp : MonoBehaviour
    {
        public FrameworkRepository Repository { get; private set; }
        public LocalProgressStore Progress { get; private set; }
        public AppScreen ScreenState { get; private set; }
        public HomeTab Tab { get; private set; }
        public string CategoryName { get; private set; }
        public string CurrentLevelId { get; private set; }
        public YarnScapesRuntime Game { get; private set; }
        private RectTransform frame;
        private GameObject canvas, page, modal;
        private readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        private int pageIndex;
        private bool onlyAvailable, myCompleted;
        private DateTime month;
        private string message;

        private System.Collections.IEnumerator Start()
        {
            Repository=new FrameworkRepository();
            var testPath=FrameworkAcceptanceCapture.OutputDirectory ?? ThemeAcceptanceCapture.OutputDirectory;
            Progress=new LocalProgressStore(testPath==null?null:System.IO.Path.Combine(testPath,"progress.json"),Repository.Config.settings);
            CategoryName="All";
            onlyAvailable=Repository.Config.hideUnavailableByDefault;
            month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
            var latest=Repository.Catalog.daily.Where(x=>x.LocalDate<=DateTime.Today).OrderByDescending(x=>x.onlineDate).FirstOrDefault();
            if(latest!=null) month=new DateTime(latest.LocalDate.Year,latest.LocalDate.Month,1);
            BuildCanvas(); ClearPage();
            Picture(page.transform,"Framework/UI/splash_app_icon",.32f,.46f,.36f,.2f);
            U.Label(page.transform,"YarnScapes",48,.15f,.36f,.7f,.07f,U.Ink,TextAnchor.MiddleCenter);
            yield return new WaitForSecondsRealtime(.5f);
            ShowHome(HomeTab.Library);
        }
        private void BuildCanvas()
        {
            canvas=new GameObject("AppCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform,false); canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(941,1672); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            if(FindObjectOfType<EventSystem>()==null) new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            UIArtV2.Backdrop(U.Panel(canvas.transform,"AppBackdrop",U.Paper));
            var go=new GameObject("AppPortraitFrame",typeof(RectTransform)); go.transform.SetParent(canvas.transform,false);
            frame=go.GetComponent<RectTransform>(); frame.anchorMin=frame.anchorMax=new Vector2(.5f,.5f); frame.sizeDelta=new Vector2(941,UIArtV2.DesignHeight);
            go.AddComponent<ReferenceArtboard>().Fit();
        }
        private void ClearPage(string reference="home")
        {
            if(modal!=null) { modal.SetActive(false); Destroy(modal); modal=null; }
            if(page!=null) { page.SetActive(false); Destroy(page); }
            foreach(var sprite in sprites.Values) if(sprite!=null) Destroy(sprite);
            sprites.Clear();
            var backdrop=U.Panel(frame,"AppPage",U.Paper);UIArtV2.Backdrop(backdrop,reference);page=backdrop.gameObject;
        }
        private void Picture(Transform parent,string resource,float x,float y,float w,float h)
        {
            if(string.IsNullOrEmpty(resource)) return;
            if(resource.StartsWith("LevelImages/"))
            {
                var go=new GameObject("Art",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage),typeof(KnitGalleryPreview));go.transform.SetParent(parent,false);
                U.Place(go.GetComponent<RectTransform>(),x,y,w,h);go.GetComponent<KnitGalleryPreview>().Set(resource);return;
            }
            if(!sprites.TryGetValue(resource,out var sprite))
            {
                var texture=Resources.Load<Texture2D>(resource); if(texture==null) return;
                sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100);
                sprites.Add(resource,sprite);
            }
            var image=U.Panel(parent,"Art",Color.white,x,y,w,h); image.sprite=sprite; image.preserveAspect=true; image.raycastTarget=false;
        }
        public void ShowHome(HomeTab tab)
        {
            if(Game!=null) { Game.gameObject.SetActive(false); Destroy(Game.gameObject); Game=null; }
            canvas.SetActive(true);ScreenState=AppScreen.Home;Tab=tab;ClearPage(tab==HomeTab.My?"collection":"home");
            var reference=tab==HomeTab.My?"collection":"home";
            ReferenceUI.Brand(page.transform,reference);
            var gear=ReferenceUI.Button(page.transform,reference,"settings","OpenSettings",ShowSettings);
            ReferenceUI.Icon(gear.transform,reference,"settings-icon",YarnIconKind.Gear);
            var heading=ReferenceUI.Text(page.transform,reference,"heading",tab==HomeTab.Library?"Library":tab==HomeTab.My?"My Collection":"Daily Weave",atPageRoot:tab==HomeTab.My);
            if(tab==HomeTab.Daily){var bounds=new Rect(120,115,700,91);UIArtV2.Place(heading.rectTransform,bounds.x,bounds.y,bounds.width,bounds.height);ReferenceUI.Typography(heading,"home","heading",bounds);}
            BuildTabs();
            if(tab==HomeTab.Library)BuildLibrary();
            else if(tab==HomeTab.My)BuildMy();
            else BuildDaily();
        }
        private const float ExtraHeight=0;
        private void BuildTabs()
        {
            var reference=Tab==HomeTab.My?"collection":"home";
            var bar=ReferenceUI.Panel(page.transform,reference,"nav",ExtraHeight);
            var names=new[]{"home","daily","collection"};var captions=new[]{"Library","Daily","My"};
            var icons=new[]{YarnIconKind.Book,YarnIconKind.Calendar,YarnIconKind.Album};
            for(var i=0;i<3;i++)
            {
                var tab=(HomeTab)i;var id="nav-"+names[i];var selected=Tab==tab;
                var button=ReferenceUI.Button(bar.transform,reference,id,"Tab"+tab,()=>{pageIndex=0;ShowHome(tab);},"",selected);
                if(!selected)button.GetComponent<ThemeButtonFeedback>().Surface.enabled=false;
                ReferenceUI.Icon(button.transform,reference,id+"-icon",icons[i],selected?Color.white:YarnTheme.Ink);
                ReferenceUI.Text(button.transform,reference,id+"-label",captions[i]).color=selected?Color.white:YarnTheme.Ink;
            }
            for(var i=1;i<=2;i++)
            {
                var line=U.Panel(bar.transform,"Divider"+i,YarnTheme.Border);line.raycastTarget=false;
                ReferenceUI.Place(line.rectTransform,reference,"nav-divider-"+i);
            }
        }
        private void BuildLibrary()
        {
            var strip=U.Scroll(page.transform,"CategoryStrip",0,0,1,1,true);
            UIArtV2.Place(strip.parent.GetComponent<RectTransform>(),49,224,846,72);
            strip.parent.GetComponent<RectMask2D>().padding=new Vector4(-12,-12,-12,-12);
            var preferred=new[]{"All","Animal","Nature","Food"};
            var categories=preferred.Concat(Repository.Catalog.categories.Select(x=>x.name).Where(x=>!preferred.Contains(x))).ToArray();
            strip.sizeDelta=new Vector2(846+Math.Max(0,categories.Length-4)*220,0);
            for(var i=0;i<categories.Length;i++)
            {
                var cat=categories[i];var caption=cat=="Animal"?"Animals":cat;
                var button=U.Button(strip,"Category_"+cat,caption,0,0,1,1,()=>{CategoryName=cat;pageIndex=0;ShowHome(HomeTab.Library);},false,cat==CategoryName);
                var starts=new[]{0,220,442,661};var widths=new[]{201,205,200,184};
                UIArtV2.Place(button.GetComponent<RectTransform>(),i<4?starts[i]:866+(i-4)*220,0,i<4?widths[i]:201,66);button.GetComponentInChildren<Text>().fontSize=38;
                if(cat!=CategoryName)button.GetComponentInChildren<ToySurface>().Skin=UIArtV2.UtilityPill;
                if(i<4)
                {
                    var id=new[]{"category-all","category-animals","category-nature","category-food"}[i];
                    ReferenceUI.Mark(button.gameObject,"home",id);var text=button.GetComponentInChildren<Text>();
                    UIArtV2.Place(text.rectTransform,0,0,widths[i],66);ReferenceUI.Typography(text,"home",id);
                    Round7Surface.Button(button,"home",id,cat==CategoryName);
                }
            }
            var selectedIndex=Array.IndexOf(categories,CategoryName);
            strip.GetComponentInParent<ScrollRect>().horizontalNormalizedPosition=selectedIndex<4?0:Mathf.Clamp01((selectedIndex-3)/(float)Math.Max(1,categories.Length-4));
            var items=(CategoryName=="All"?Repository.Category(Repository.Config.defaultCategory,onlyAvailable).Concat(Repository.Catalog.levels.Where(x=>!onlyAvailable||x.available)).GroupBy(x=>x.levelId).Select(x=>x.First()):Repository.Category(CategoryName,onlyAvailable))
                .Where(x=>Progress.Settings.showCompleted||Progress.Get(x.levelId)?.completed!=true).ToArray();
            var last=Repository.Find(Progress.LastLevelId);var saved=last==null?null:Progress.Get(last.levelId);
            var resumable=last!=null&&last.available&&saved!=null&&!saved.completed&&saved.filledCells>0;
            var featured=resumable?last:items.FirstOrDefault(x=>x.available);
            if(featured!=null)BuildFeatured(featured,resumable?saved:null);
            ReferenceUI.Text(page.transform,"home","gallery-heading");
            ReferenceUI.Sparks(page.transform,"home");
            var count=Math.Max(1,(items.Length+3)/4);pageIndex=Mathf.Clamp(pageIndex,0,count-1);
            var slots=new[]{"forest","fox","cake","bloom"};
            var selected=items.Skip(pageIndex*4).Take(4).ToArray();
            for(var i=0;i<selected.Length;i++)
            {
                BuildCard(page.transform,selected[i],"home",slots[i],false);
            }
            BuildPager(count,831);
        }
        private void BuildFeatured(CatalogLevel entry,LevelProgressRecord saved)
        {
            var panel=ReferenceUI.Panel(page.transform,"home","resume-panel");panel.name="FeaturedArtwork";
            ReferenceUI.Text(panel.transform,"home","resume-heading",saved==null?"Start weaving":"Continue weaving");
            var mat=ReferenceUI.Panel(panel.transform,"home","resume-art-frame");
            var clip=U.Panel(mat.transform,"ArtViewport",Color.white,.035f,.045f,.93f,.91f);
            ReferenceUI.Place(clip.rectTransform,"home","resume-art");
            clip.sprite=U.Rounded;clip.type=Image.Type.Sliced;clip.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            Picture(clip.transform,entry.sourceResource,0,0,1,1);
            ArtworkStatusBadge.Create(clip.transform,entry.levelId,Progress.Get(entry.levelId),entry.available);
            var title=ReferenceUI.Text(panel.transform,"home","resume-title",ArtworkTitle(entry));
            if(saved!=null)
            {
                var progress=U.ProgressBar(panel.transform,"ResumeProgress",Percent(saved)/100f,0,0,1,1);
                ReferenceUI.Place(progress.transform.parent.GetComponent<RectTransform>(),"home","resume-progress");ReferenceUI.Text(panel.transform,"home","resume-percent",Percent(saved)+"%");
            }
            else
            {
                var text=U.Label(panel.transform,"Pick a color. Make it yours.",31,0,0,1,1,U.Muted,TextAnchor.MiddleLeft);
                UIArtV2.Place(text.rectTransform,395,213,415,72);
            }
            var action=ReferenceUI.Button(panel.transform,"home","resume",saved==null?"StartFeatured":"ContinueLast",()=>OpenLevel(entry.levelId),saved==null?"LET'S WEAVE":"KEEP WEAVING");
            ReferenceUI.Icon(action.transform,"home","resume-play",YarnIconKind.Play,YarnTheme.Ivory);
        }
        private void BuildCard(Transform parent,CatalogLevel entry,string reference,string slot,bool completed)
        {
            var rect=ReferenceUI.Node(reference,slot).Bounds;
            var button=U.Button(parent,"LevelCard_"+entry.levelId,"",0,0,1,1,()=>OpenLevel(entry.levelId));
            UIArtV2.Place(button.GetComponent<RectTransform>(),rect.x,rect.y,rect.width,rect.height);
            ReferenceUI.Mark(button.gameObject,reference,slot);
            button.GetComponent<ThemeButtonFeedback>().Surface.enabled=false;
            var paper=U.Card(button.transform,"ArtworkMat",0,0,1,1);paper.raycastTarget=false;
            Round7Surface.Panel(paper,reference,slot);
            var art=U.Panel(button.transform,"ArtViewport",Color.white);UIArtV2.Place(art.rectTransform,14,12,rect.width-28,rect.height-72);
            ReferenceUI.Place(art.rectTransform,reference,slot+"-art");
            art.sprite=U.Rounded;art.type=Image.Type.Sliced;art.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            if(entry.available)Picture(art.transform,entry.sourceResource,0,0,1,1);
            else U.Label(art.transform,"Coming soon",34,.05f,.1f,.9f,.8f,U.Muted,TextAnchor.MiddleCenter);
            ArtworkStatusBadge.Create(art.transform,entry.levelId,Progress.Get(entry.levelId),entry.available);
            var title=ReferenceUI.Text(button.transform,reference,slot+"-title",ArtworkTitle(entry));
            if(completed)
            {
                var available=ReferenceUI.Node(reference,slot+"-check").Bounds.x-ReferenceLabel.Style(reference,slot+"-title").inkRect[0]-12;
                ReferenceUI.Typography(title,reference,slot+"-title",maxWidth:available);
                ReferenceUI.Icon(button.transform,reference,slot+"-check",YarnIconKind.Check,YarnTheme.Teal);
            }
        }
        private void BuildPager(int count,float top)
        {
            var pager=page.AddComponent<GallerySwipePager>();
            pager.Top=Tab==HomeTab.Library?894:397;pager.Bottom=Tab==HomeTab.Library?1496:1322;
            pager.TurnPage=direction=>{var next=Mathf.Clamp(pageIndex+direction,0,count-1);if(next!=pageIndex){pageIndex=next;ShowHome(Tab);}};
        }
        public static string ArtworkTitle(LevelCatalogEntry entry)=>entry==null?"Your artwork":FriendlyTitle(entry.levelId,entry.displayName);
        public static string FriendlyTitle(string id,string fallback)
        {
            switch(id)
            {
                case "level_326863":return "Rainbow Star";case "level_326861":return "Cozy Cat";
                case "level_326859":return "Berry Scoop";case "level_326844":return "Purple Bloom";
                case "level_332201":return "Autumn Harvest";case "level_374985":return "Toy Basket";
                case "level_325102":return "Wild Spirit";case "level_338372":return "Little Garden";
                case "level_305683":return "Candy Circle";case "level_374992":return "Pop Party";
                default:return string.IsNullOrWhiteSpace(fallback)?"Your artwork":fallback;
            }
        }
        private static int Percent(LevelProgressRecord record)=>record==null||record.totalCells==0?0:Mathf.RoundToInt(100f*record.filledCells/record.totalCells);
        private void BuildMy()
        {
            var background=ReferenceUI.Panel(page.transform,"collection","album-panel",0,ExtraHeight);
            // The sampled backdrop is the first child; the album must sit above it.
            background.transform.SetSiblingIndex(1);
            var done=Progress.Records.Count(x=>x.completed);var ongoing=Progress.Records.Count(x=>x.filledCells>0&&!x.completed);
            ReferenceUI.Text(background.transform,"collection","summary",done+" completed • "+ongoing+" in progress");
            ReferenceUI.Button(background.transform,"collection","in-progress","MyInProgress",()=>{myCompleted=false;pageIndex=0;ShowHome(Tab);},null,!myCompleted);
            ReferenceUI.Button(background.transform,"collection","completed","MyCompleted",()=>{myCompleted=true;pageIndex=0;ShowHome(Tab);},null,myCompleted);
            var items=Progress.Records.Reverse().Where(x=>x.completed==myCompleted&&x.filledCells>0).Select(x=>Repository.Find(x.levelId)).Where(x=>x!=null&&x.available).ToArray();
            var count=Math.Max(1,(items.Length+5)/6);pageIndex=Mathf.Clamp(pageIndex,0,count-1);
            var selected=items.Skip(pageIndex*6).Take(6).ToArray();var slots=new[]{"forest","fox","cake","bloom","moon","cottage"};
            for(var i=0;i<selected.Length;i++)
            {
                BuildCard(page.transform,selected[i],"collection",slots[i],myCompleted);
            }
            if(items.Length==0)
            {
                var empty=U.Label(page.transform,myCompleted?"Your finished pieces will live here":"Your next masterpiece starts here",44,.1f,.4f,.8f,.17f,U.Ink,TextAnchor.MiddleCenter,true);
            }
            var last=Repository.Find(Progress.LastLevelId);var saved=last==null?null:Progress.Get(last.levelId);
            var resume=last!=null&&last.available&&saved!=null&&!saved.completed&&saved.filledCells>0;
            // Resume is outside the panel's local coordinate system, but follows its contract rect.
            var action=ReferenceUI.Button(page.transform,"collection","resume",resume?"CollectionContinue":"BrowseLibrary",()=>{if(resume)OpenLevel(last.levelId);else ShowHome(HomeTab.Library);},resume?"KEEP WEAVING":"EXPLORE LIBRARY",atPageRoot:true);
            ReferenceUI.Icon(action.transform,"collection","resume-play",YarnIconKind.Play,YarnTheme.Ivory);
            ReferenceUI.Sparks(page.transform,"collection",n=>n.rect[1]<1000);
            ReferenceUI.Sparks(page.transform,"collection",n=>n.rect[1]>1000,ExtraHeight);
            if(count>1)BuildPager(count,243);
        }
        private void BuildDaily()
        {
            U.Button(page.transform,"PreviousMonth","‹",.06f,.796f,.14f,.045f,()=>{month=month.AddMonths(-1);ShowHome(Tab);});
            U.Label(page.transform,month.ToString("MMMM yyyy"),36,.22f,.793f,.56f,.05f,U.Ink,TextAnchor.MiddleCenter);
            U.Button(page.transform,"NextMonth","›",.8f,.796f,.14f,.045f,()=>{month=month.AddMonths(1);ShowHome(Tab);});
            var cal=U.Card(page.transform,"Calendar",.045f,.39f,.91f,.39f);
            var weekdays=new[]{"S","M","T","W","T","F","S"};
            for(var i=0;i<7;i++) U.Label(cal.transform,weekdays[i],26,i/7f,.88f,1/7f,.1f,U.Muted,TextAnchor.MiddleCenter);
            var offset=(int)month.DayOfWeek;
            for(var day=1;day<=DateTime.DaysInMonth(month.Year,month.Month);day++)
            {
                var date=month.AddDays(day-1); var daily=Repository.Catalog.daily.FirstOrDefault(x=>x.LocalDate==date);
                var item=daily==null?null:Repository.Find(daily.levelId); var slot=offset+day-1;
                var caption=day.ToString()+(daily==null?"":item?.available==true?"\nPlay":"\nSoon");
                var button=U.Button(cal.transform,"DailyDay_"+day,caption,(slot%7)/7f,.74f-(slot/7)*.145f,1/7f,.14f,()=>{if(item!=null)OpenLevel(item.levelId);},false,date==DateTime.Today);
                button.interactable=item!=null && date<=DateTime.Today;
                button.GetComponentInChildren<Text>().fontSize=24;
            }
            var today=Repository.Catalog.daily.FirstOrDefault(x=>x.LocalDate==DateTime.Today);
            U.Label(page.transform,today==null?"No daily piece for today yet":"Today's little masterpiece",34,.06f,.30f,.88f,.055f,U.Ink,TextAnchor.MiddleCenter);
            U.Label(page.transform,"Browse "+Repository.Catalog.daily.Length+" daily pieces.\nMore artwork will be available soon.",27,.09f,.205f,.82f,.085f,U.Muted,TextAnchor.MiddleCenter);
            if(today!=null) U.Button(page.transform,"OpenToday","TODAY'S ARTWORK",.22f,.13f,.56f,.055f,()=>OpenLevel(today.levelId),true);
        }
        public void OpenLevel(string id)
        {
            if(ScreenState==AppScreen.Playing) return;
            var entry=Repository.Find(id);
            if(entry==null || !entry.available) { Notice("This artwork is not available on this device yet."); return; }
            if(Progress.Get(id)?.completed==true) { ShowComplete(id); return; }
            StartGame(id);
        }
        private void StartGame(string id)
        {
            if(new ResourcesLevelRepository().Load(id)==null) { Notice("This artwork could not be opened. Please try another piece."); return; }
            CurrentLevelId=id; ScreenState=AppScreen.Playing; canvas.SetActive(false);
            var obj=new GameObject("ActiveGameSession"); obj.transform.SetParent(transform,false);
            Game=obj.AddComponent<YarnScapesRuntime>(); Game.LaunchLevelId=id; Game.SharedProgress=Progress;
            Game.HomeRequested=()=>ShowHome(Tab); Game.LevelCompleted=ShowComplete;
        }
        public void ShowComplete(string id)
        {
            if(Game!=null) { Game.gameObject.SetActive(false); Destroy(Game.gameObject); Game=null; }
            canvas.SetActive(true); CurrentLevelId=id; ScreenState=AppScreen.Complete; ClearPage();
            var entry=Repository.Find(id);
            U.Label(page.transform,"Beautifully woven!",55,.06f,.865f,.88f,.075f,U.Ink,TextAnchor.MiddleCenter);
            U.Label(page.transform,"Saved to My Collection",28,.1f,.81f,.8f,.04f,U.Muted,TextAnchor.MiddleCenter);
            Picture(page.transform,entry.sourceResource,.09f,.33f,.82f,.45f);
            U.Button(page.transform,"CompleteHome","BACK TO LIBRARY",.08f,.205f,.84f,.065f,()=>{pageIndex=0;ShowHome(HomeTab.Library);},true);
            var next=Repository.NextAvailable(id,CategoryName=="All"?Repository.Config.defaultCategory:CategoryName);
            U.Button(page.transform,"NextArtwork",next==null?"All caught up":"Next artwork",.08f,.115f,.39f,.06f,()=>{if(next!=null)OpenLevel(next.levelId);}).interactable=next!=null;
            U.Button(page.transform,"ReplayArtwork","Weave again",.53f,.115f,.39f,.06f,()=>Confirm("Start this artwork again? Its current progress will be cleared.",()=>{Progress.DeleteLevel(id);StartGame(id);}));
        }
        private void ShowSettings()
        {
            ScreenState=AppScreen.Settings; ClearPage();
            U.Label(page.transform,"Settings",55,.06f,.89f,.8f,.07f);
            var settings=Progress.Settings;
            SettingRow("Music","Music",settings.musicEnabled,.73f,()=>settings.musicEnabled=!settings.musicEnabled);
            SettingRow("Sound","Weaving sounds",settings.soundEnabled,.63f,()=>settings.soundEnabled=!settings.soundEnabled);
            SettingRow("AutoColor","Auto-select next color",settings.autoSwitchColor,.53f,()=>settings.autoSwitchColor=!settings.autoSwitchColor);
            SettingRow("ShowCompleted","Show completed artwork",settings.showCompleted,.43f,()=>settings.showCompleted=!settings.showCompleted);
            SettingRow("Available","Only playable artwork",onlyAvailable,.33f,()=>onlyAvailable=!onlyAvailable);
            U.Button(page.transform,"SettingsBack","BACK",.07f,.12f,.86f,.065f,()=>ShowHome(Tab),true);
            if(!string.IsNullOrEmpty(message)) U.Label(page.transform,message,26,.08f,.25f,.84f,.1f,U.Muted);
        }
        private void SettingRow(string name,string caption,bool state,float y,Action action)
        {
            U.Label(page.transform,caption,31,.07f,y,.65f,.06f);
            U.Button(page.transform,"Setting_"+name,state?"ON":"OFF",.75f,y,.18f,.06f,()=>{action();Progress.SaveSettings();message=Progress.LastError;ShowSettings();},false,state);
        }
        private void Notice(string text) { Confirm(text,null); }
        private void Confirm(string text,Action confirm)
        {
            if(modal!=null) return;
            modal=U.Panel(frame,"AppDialog",new Color(0,0,0,.38f)).gameObject;
            var box=U.Card(modal.transform,"DialogBody",.07f,.34f,.86f,.32f);
            U.Label(box.transform,text,33,.08f,.38f,.84f,.52f,U.Ink,TextAnchor.MiddleCenter);
            U.Button(box.transform,"DialogCancel",confirm==null?"GOT IT":"CANCEL",.08f,.09f,confirm==null ? .84f : .39f,.19f,CloseModal);
            if(confirm!=null) U.Button(box.transform,"DialogConfirm","CONFIRM",.53f,.09f,.39f,.19f,()=>{CloseModal();confirm();},true);
        }
        private void CloseModal() { if(modal!=null) {modal.SetActive(false);Destroy(modal);modal=null;} }
        private void Update()
        {
            if(ScreenState==AppScreen.Playing || !Input.GetKeyDown(KeyCode.Escape))return;
            if(modal!=null) CloseModal();
            else if(ScreenState!=AppScreen.Home || Tab!=HomeTab.Library) ShowHome(HomeTab.Library);
            else Confirm("Leave the game? Your progress has been saved.",Application.Quit);
        }
        private void OnDestroy() { foreach(var sprite in sprites.Values) if(sprite!=null) Destroy(sprite); }
    }
}
