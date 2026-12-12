using System.Linq;
using UnityEngine;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        public void ShowHome(HomeTab tab)
        {
            Rect? area=ScreenState==AppScreen.Home && pageScroll ? ScreenBounds(pageScroll.viewport) : (Rect?)null;
            transitions.Navigate(()=>BuildHome(tab),area);
        }

        private void ChangeCollectionFilter(bool completed,RectTransform filters)
        {
            if (myCompleted==completed && !transitions.HasPending) return;
            var area=ScreenBounds(pageScroll.viewport);
            area.yMax=Mathf.Clamp(ScreenBounds(filters).yMin,area.yMin,area.yMax);
            transitions.Navigate(()=>
            {
                myCompleted=completed;
                BuildHome(HomeTab.My);
            },area);
        }

        private void BuildHome(HomeTab tab)
        {
            if (Game != null) { Game.gameObject.SetActive(false); Destroy(Game.gameObject); Game = null; }
            canvas.SetActive(true);
            ScreenState = AppScreen.Home;
            Tab = tab;
            ClearPage();
            if (tab == HomeTab.Library)
            {
                BuildWarmLibrary();
                return;
            }
            BuildWarmHome(tab);
        }

        private string LastPlayableLevelId()
        {
            var last = Progress.LastLevelId;
            if (Repository.Find(last)?.available == true) return last;
            return Progress.Records.LastOrDefault(record => record.filledCells > 0 && !record.completed &&
                Repository.Find(record.levelId)?.available == true)?.levelId;
        }

    }
}
