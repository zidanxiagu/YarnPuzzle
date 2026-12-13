using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        private string TabCaption => Tab==HomeTab.My ? WarmText.Get("tab.collection")
            : Tab==HomeTab.Daily ? WarmText.Get("tab.daily") : WarmText.Get("tab.library");

        private static string ArtworkCategory(CatalogLevel entry)
        {
            var category = (entry.categories ?? "").Split(',').Select(value => value.Trim())
                .FirstOrDefault(value => value.Length>0 && value!="New" && value!="For You" && value!="All");
            if (string.IsNullOrEmpty(category)) category=entry.groupCategory ?? "Artwork";
            return WarmText.Category(category);
        }

        private void ShowSettings() => transitions.Navigate(BuildSettings);

        private void BuildSettings()
        {
            if (ScreenState!=AppScreen.Settings) settingsOrigin=ScreenState;
            ScreenState=AppScreen.Settings;
            ClearPage();
            var shell = CreateWarmPage(false,out var logical);
            var prefs = Progress.Settings;
            WarmSettingsPage.Option Option(string id,string caption,Func<bool> read,Action change)
            {
                return new WarmSettingsPage.Option("Setting_"+id,caption,read,() => {
                    change();
                    Progress.SaveSettings();
                    message=Progress.LastError;
                });
            }
            var options = new[] {
                Option("Music",WarmText.Get("settings.music"),()=>prefs.musicEnabled,()=>prefs.musicEnabled=!prefs.musicEnabled),
                Option("Sound",WarmText.Get("settings.sounds"),()=>prefs.soundEnabled,()=>prefs.soundEnabled=!prefs.soundEnabled),
                Option("Haptics",WarmText.Get("settings.haptics"),()=>!prefs.hapticsDisabled,()=>
                {
                    prefs.hapticsDisabled=!prefs.hapticsDisabled;
                    // Press feedback reads this flag directly so a toggle takes effect on the
                    // very next tap instead of after the next page rebuild.
                    WarmHaptics.SetEnabled(!prefs.hapticsDisabled);
                }),
                Option("ReduceMotion",WarmText.Get("settings.reduceMotion"),()=>prefs.reduceMotion,()=>prefs.reduceMotion=!prefs.reduceMotion),
                Option("AutoColor",WarmText.Get("settings.autoColor"),()=>prefs.autoSwitchColor,()=>prefs.autoSwitchColor=!prefs.autoSwitchColor),
                Option("ShowCompleted",WarmText.Get("settings.showCompleted"),()=>prefs.showCompleted,()=>prefs.showCompleted=!prefs.showCompleted),
                Option("Available",WarmText.Get("settings.onlyPlayable"),()=>OnlyAvailable,
                    ()=>prefs.availability=OnlyAvailable ? ArtworkAvailability.All : ArtworkAvailability.Playable)
            };
            WarmSettingsPage.Build(shell.Content,logical,ReturnFromSettings,"SettingsBack",options,message,
                settingsOrigin==AppScreen.Complete ? WarmText.Get("page.weavePicker") : TabCaption,()=>message);
        }

        private void ReturnFromSettings()
        {
            if (settingsOrigin==AppScreen.Complete)
            {
                transitions.Navigate(()=>
                {
                    ScreenState=AppScreen.Complete;
                    ClearPage();
                    BuildCompletedPage(Repository.Find(CurrentLevelId));
                });
            }
            else ShowHome(Tab);
        }

        private void BuildCompletedPage(CatalogLevel entry)
        {
            var shell = CreateWarmPage(true,out var logical);
            var body = WarmUI.Scroll(shell.Content,"CompletedPiece",out pageScroll);
            float pad = WarmUI.Padding(logical.x);
            float width = body.rect.width-2*pad;
            float y=WarmUI.Mast(body,logical.x,logical.y,ShowSettings,()=>ShowHome(Tab),"CompleteBack",TabCaption)+4;
            y+=WarmUI.Title(body,ArtworkTitle(entry),logical.x,pad,y,width)+18;
            float imageHeight=Mathf.Clamp(logical.y*.42f,220,370);
            var mat=WarmUI.Box(body,"ArtworkMat",pad,y,width,imageHeight+16);
            WarmLibraryPrimitives.Paint(mat,WarmLibraryPrimitives.Kind.HeroMat);
            var holder=WarmUI.Box(mat,"ArtViewport",8+(width-16)*.025f,8,(width-16)*.95f,imageHeight);
            var preview=CreateArtwork(holder);
            preview.Set(entry.sourceResource);
            preview.GetComponent<RawImage>().color=Color.clear;
            y+=imageHeight+32;

            WarmUI.Label(body,"PieceCategory",ArtworkCategory(entry),pad,y,width-108,23,WarmLibraryFonts.BodySize,WarmUI.Muted);
            var check=WarmUI.Box(body,"FinishedCheck",pad+width-87,y+5,13,13);
            WarmLibraryPrimitives.Paint(check,WarmLibraryPrimitives.Kind.Complete);
            WarmUI.Label(body,"FinishedStatus",WarmText.Get("detail.completed"),pad+width-72,y,72,23,WarmLibraryFonts.CaptionSize,WarmUI.Green,
                align:TextAnchor.MiddleRight);
            y+=47;
            WarmUI.Button(body,"CompleteHome",WarmText.Get("detail.backToLibrary"),pad,y,width,()=>ShowHome(HomeTab.Library),arrow:true);
            y+=55;
            var next=NextUnfinished(entry.levelId);
            float half=(width-12)/2;
            var nextButton=WarmUI.Button(body,"NextArtwork",
                WarmText.Get(next==null?"detail.listComplete":"detail.next"),
                pad,y,half,()=>{if(next!=null)OpenLevel(next);},next!=null);
            nextButton.interactable=next!=null;
            WarmUI.Button(body,"ReplayArtwork",WarmText.Get("detail.weaveAgain"),pad+half+12,y,half,()=>ConfirmReplay(entry.levelId));
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y+64);
            WarmFocus.Begin(body);
        }
    }
}
