using System;
using System.Linq;
using System.Collections.Generic;
using YarnScapes.Infrastructure;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;
using YarnScapes.Presentation.Blueprint;

namespace YarnScapes.Presentation
{
    public sealed partial class YarnScapesApp
    {
        // Display order for the five pieces in the approved Library opening spread.
        // Every other catalog entry follows in repository order and remains accessible.
        private static readonly string[] OpeningPieces = { "level_90000001", "level_90000003", "level_90000002", "level_90000008", "level_90000007" };
        private static readonly string[] OpeningCategories = { "All", "Animal", "Nature", "Objects", "Mandala" };
        private readonly Dictionary<string,LevelDefinition> libraryCharts = new Dictionary<string,LevelDefinition>();
        private readonly ResourcesLevelRepository libraryLevels = new ResourcesLevelRepository();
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

            var pieces = items.Select(ToLibraryPiece).ToArray();
            WarmLibraryPage.Piece featured = null;
            if (CategoryName == "All")
            {
                var recent = LastPlayableLevelId();
                bool InProgress(WarmLibraryPage.Piece p) => p.Available && p.Progress > 0 && !p.Completed;
                featured = pieces.FirstOrDefault(p => p.Id == recent && InProgress(p)) ??
                    Progress.Records.Reverse().Where(r => r.filledCells > 0 && !r.completed)
                        .Select(r => pieces.FirstOrDefault(p => p.Id == r.levelId && InProgress(p))).FirstOrDefault(p => p != null) ??
                    pieces.FirstOrDefault(p => p.Available && !p.Completed);
            }
            else
            {
                string spotlight = CategoryName == "New" ? "level_90000004" :
                    CategoryName == "For You" ? "level_90000007" : null;
                featured = pieces.FirstOrDefault(p => p.Available && p.Id == spotlight);
            }
            featured ??= pieces.FirstOrDefault(p => p.Available);

            return new WarmLibraryPage.Bindings {
                Categories = categories, SelectedCategory = selected, Resume = featured, Pieces = pieces,
                SelectCategory = index =>
                {
                    if (index < 0 || index >= categories.Length || categories[index] == CategoryName) return;
                    // Apply the selected category when swapping the feed, so a cancelled
                    // transition cannot leave the header and content on different tabs.
                    transitions.Navigate(() => {
                        CategoryName = categories[index];
                        BuildHome(HomeTab.Library);
                    }, ScreenBounds(pageScroll.viewport));
                },
                OpenSettings = ShowSettings, OpenPiece = OpenLevel,
                Continue = () => { if (featured != null) OpenLevel(featured.Id); },
                ClearFilters = () => {
                    CategoryName = "All";
                    Progress.Settings.showCompleted = true;
                    Progress.SaveSettings();
                    ShowHome(HomeTab.Library);
                },
                DrawArtwork = DrawWarmArtwork,
                DrawFinished = DrawFinishedPattern
            };
        }

        private void DrawFinishedPattern(RectTransform rect,WarmLibraryPage.Piece piece)
        {
            var entry = Repository.Find(piece.Id);
            if (entry == null || !entry.available) return;
            var preview = CreateArtwork(rect);
            preview.Set(entry.sourceResource);
            preview.GetComponent<RawImage>().color = Color.clear;
        }

        private WarmLibraryPage.Piece ToLibraryPiece(CatalogLevel entry)
        {
            var saved = Progress.Get(entry.levelId);
            int total = saved != null && saved.totalCells > 0 ? saved.totalCells : entry.paintableCells;
            if (!libraryCharts.TryGetValue(entry.levelId,out var chart) && entry.available)
                libraryCharts[entry.levelId] = chart = libraryLevels.Load(entry.levelId);
            return new WarmLibraryPage.Piece {
                Chart = chart, Filled = saved?.filledCells ?? 0, Total = total,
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
