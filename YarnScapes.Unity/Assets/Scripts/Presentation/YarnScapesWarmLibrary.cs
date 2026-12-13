using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        // Display order for the four pieces in the approved Library opening spread.
        // Every other catalog entry follows in repository order and remains accessible.
        private static readonly string[] OpeningPieces = { "level_90000001", "level_90000003", "level_90000002", "level_90000008" };
        // "New" sits second so a narrow phone can still reach it. At 360 the last tabs overflow
        // and the strip shows a fade plus a sliver of the next tab; the deprecated layout pushed
        // New onto a silent second page, where no measurement ever found it reachable.
        private static readonly string[] OpeningCategories = { "All", "New", "Animal", "Nature", "Objects", "Mandala" };
        private Canvas pageCanvas;
        private RectTransform pageViewport;
        private ScrollRect pageScroll;
        private Vector2Int layoutPixels;
        private Rect layoutSafeArea;
        private float layoutScale;
        private Vector2 layoutSize;

        private void BuildWarmLibrary()
        {
            var shell = CreateWarmPage(true,out var logical);
            pageScroll = WarmLibraryPage.Build(shell.Content, logical,
                Mathf.Max(1,Mathf.RoundToInt(layoutScale)), GetLibraryBindings());
        }

        private ApprovedWarmFrame CreateWarmPage(bool navigation,out Vector2 logical)
        {
            layoutPixels = new Vector2Int(Screen.width,Screen.height);
            layoutSafeArea = Screen.safeArea;
            bool library = navigation && ScreenState == AppScreen.Home && Tab == HomeTab.Library;
            var shell = WarmUI.Frame(canvas.transform,library ? "WarmLibraryCanvas" : "WarmPageCanvas",
                library ? "WarmLibraryViewport" : "WarmPageViewport",navigation,out pageCanvas,out pageViewport);
            logical = pageViewport.rect.size;
            layoutSize = logical;
            layoutScale = pageCanvas.scaleFactor;
            if (navigation) WarmLibraryControls.Navigation(shell.Navigation,logical,Tab,SelectNavigationTab);
            return shell;
        }

        private void SelectNavigationTab(HomeTab tab)
        {
            if (ScreenState==AppScreen.Home && tab==Tab)
            {
                CancelNavigation();
                return;
            }
            ShowHome(tab);
        }

        private bool CancelNavigation()
        {
            if (!transitions.CancelPending()) return false;
            var frame=pageViewport ? pageViewport.GetComponent<ApprovedWarmFrame>() : null;
            if (frame && frame.Navigation.gameObject.activeSelf)
                WarmLibraryControls.Navigation(frame.Navigation,pageViewport.rect.size,Tab,SelectNavigationTab);
            return true;
        }

        private void CloseWarmPage()
        {
            if (completedSession)
            {
                completedSession.gameObject.SetActive(false);
                Destroy(completedSession.gameObject);
                completedSession=null;
            }
            if (!pageCanvas) return;
            pageCanvas.gameObject.SetActive(false);
            Destroy(pageCanvas.gameObject);
            pageCanvas = null;
            pageViewport = null;
            pageScroll = null;
        }

        private WarmLibraryPage.Bindings GetLibraryBindings()
        {
            var categories = OpeningCategories.Concat(Repository.Catalog.categories.Select(c => c.name))
                .Where(c => !string.IsNullOrEmpty(c)).Distinct().ToArray();
            int selected = Array.IndexOf(categories, CategoryName);
            if (selected < 0) { selected = 0; CategoryName = "All"; }

            var catalog = Repository.Category(CategoryName, OnlyAvailable)
                .Where(entry => Progress.Settings.showCompleted || Progress.Get(entry.levelId)?.completed != true);
            if (CategoryName == "All")
                catalog = catalog.OrderBy(entry =>
                {
                    int index = Array.IndexOf(OpeningPieces, entry.levelId);
                    return index >= 0 ? index : OpeningPieces.Length;
                });
            var items = catalog.ToArray();
            browseSequence = items.Where(entry => entry.available).Select(entry => entry.levelId).ToArray();

            WarmLibraryPage.Piece featured = null;
            if (CategoryName == "All")
            {
                var recent = LastPlayableLevelId();
                var next = items.FirstOrDefault(e => e.levelId == recent && IsUnfinished(e)) ??
                    Progress.Records.Reverse().Where(r => r.filledCells > 0 && !r.completed)
                        .Select(r => items.FirstOrDefault(e => e.available && e.levelId == r.levelId)).FirstOrDefault(e => e != null) ??
                    items.FirstOrDefault(IsUnfinished);
                if (next != null) featured = ToLibraryPiece(next);
            }

            return new WarmLibraryPage.Bindings {
                Categories = categories, SelectedCategory = selected, Resume = featured,
                Pieces = items.Select(ToLibraryPiece).ToArray(),
                SelectCategory = index =>
                {
                    if (index >= 0 && index < categories.Length) { CategoryName = categories[index]; ShowHome(HomeTab.Library); }
                },
                OpenSettings = ShowSettings, OpenPiece = OpenLevel,
                Continue = () => { if (featured != null) OpenLevel(featured.Id); },
                ClearFilters = () => {
                    CategoryName = "All";
                    Progress.Settings.showCompleted = true;
                    Progress.SaveSettings();
                    ShowHome(HomeTab.Library);
                },
                DrawArtwork = DrawWarmArtwork
            };
        }

        private bool IsUnfinished(CatalogLevel entry) => entry.available && Progress.Get(entry.levelId)?.completed != true;

        private WarmLibraryPage.Piece ToLibraryPiece(CatalogLevel entry)
        {
            var saved = Progress.Get(entry.levelId);
            int total = saved != null && saved.totalCells > 0 ? saved.totalCells : entry.paintableCells;
            return new WarmLibraryPage.Piece {
                Id = entry.levelId, Title = ArtworkTitle(entry), Available = entry.available,
                Progress = saved?.completed == true ? 1f : (saved != null && total > 0 ? Mathf.Clamp01((float)saved.filledCells / total) : 0f),
                Completed = saved?.completed == true
            };
        }

        private void DrawWarmArtwork(RectTransform viewport, WarmLibraryPage.Piece piece)
            => DrawWarmArtwork(viewport, piece, false);

        private void DrawWarmArtwork(RectTransform viewport, WarmLibraryPage.Piece piece, bool collectionThumbnail)
        {
            var entry = Repository.Find(piece.Id);
            if (entry == null || !entry.available) return;
            var art = CreateArtwork(viewport);
            if (collectionThumbnail) art.SetCollection(entry.sourceResource, entry.width, entry.height, Progress.Get(piece.Id));
            else art.Set(entry.sourceResource, entry.width, entry.height, Progress.Get(piece.Id));
            // The illustration is transparent. The card supplies the same neutral mat for every subject.
            art.GetComponent<RawImage>().color = Color.clear;
        }
    }
}
