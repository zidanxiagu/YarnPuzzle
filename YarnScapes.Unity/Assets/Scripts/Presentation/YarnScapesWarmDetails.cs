using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        private string TabCaption => Tab==HomeTab.My ? "Collection" : Tab==HomeTab.Daily ? "Daily" : "Library";

        private static string ArtworkCategory(CatalogLevel entry)
        {
            var category = (entry.categories ?? "").Split(',').Select(value => value.Trim())
                .FirstOrDefault(value => value.Length>0 && value!="New" && value!="For You" && value!="All");
            if (string.IsNullOrEmpty(category)) category=entry.groupCategory ?? "Artwork";
            return category=="Animal" ? "Animals" : category;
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
                Option("Music","Music",()=>prefs.musicEnabled,()=>prefs.musicEnabled=!prefs.musicEnabled),
                Option("Sound","Weaving sounds",()=>prefs.soundEnabled,()=>prefs.soundEnabled=!prefs.soundEnabled),
                Option("Haptics","Completion haptics",()=>!prefs.hapticsDisabled,()=>prefs.hapticsDisabled=!prefs.hapticsDisabled),
                Option("ReduceMotion","Reduce completion motion",()=>prefs.reduceMotion,()=>prefs.reduceMotion=!prefs.reduceMotion),
                Option("AutoColor","Auto-select next color",()=>prefs.autoSwitchColor,()=>prefs.autoSwitchColor=!prefs.autoSwitchColor),
                Option("ShowCompleted","Show completed artwork",()=>prefs.showCompleted,()=>prefs.showCompleted=!prefs.showCompleted),
                Option("Available","Only playable artwork",()=>OnlyAvailable,
                    ()=>prefs.availability=OnlyAvailable ? ArtworkAvailability.All : ArtworkAvailability.Playable)
            };
            WarmSettingsPage.Build(shell.Content,logical,ReturnFromSettings,"SettingsBack",options,message,
                settingsOrigin==AppScreen.Complete ? "Artwork" : TabCaption,()=>message);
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

            WarmUI.Label(body,"PieceCategory",ArtworkCategory(entry),pad,y,width-108,23,16,WarmUI.Muted);
            var check=WarmUI.Box(body,"FinishedCheck",pad+width-87,y+5,13,13);
            WarmLibraryPrimitives.Paint(check,WarmLibraryPrimitives.Kind.Complete);
            WarmUI.Label(body,"FinishedStatus","Completed",pad+width-72,y,72,23,WarmLibraryFonts.CaptionSize,WarmUI.Green,
                align:TextAnchor.MiddleRight);
            y+=47;
            WarmUI.Button(body,"CompleteHome","Back to library",pad,y,width,()=>ShowHome(HomeTab.Library),arrow:true);
            y+=55;
            var next=NextUnfinished(entry.levelId);
            float half=(width-8)/2;
            var nextButton=WarmUI.Button(body,"NextArtwork",next==null?"List complete":"Next artwork",
                pad,y,half,()=>{if(next!=null)OpenLevel(next);},next!=null);
            nextButton.interactable=next!=null;
            WarmUI.Button(body,"ReplayArtwork","Weave again",pad+half+8,y,half,()=>ConfirmReplay(entry.levelId));
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y+64);
        }
    }
}
