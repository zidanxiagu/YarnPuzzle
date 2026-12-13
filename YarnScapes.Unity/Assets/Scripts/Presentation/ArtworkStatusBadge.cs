using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public enum ArtworkProgressState { NotStarted, InProgress, Completed, Unavailable }

    // A footer within the existing thumbnail slot keeps the status off the artwork.
    public sealed class ArtworkStatusBadge : MonoBehaviour
    {
        public const float Height = 52;
        public string LevelId { get; private set; }
        public ArtworkProgressState State { get; private set; }
        public int Percentage { get; private set; }
        public string Caption { get; private set; }

        internal static int Percent(LevelProgressRecord record)
        {
            if (record == null) return 0;
            if (record.completed) return 100;
            if (record.filledCells <= 0 || record.totalCells <= 0) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(100f * record.filledCells / record.totalCells), 1, 99);
        }

        public static ArtworkStatusBadge Create(Transform viewport, string levelId, LevelProgressRecord progress, bool available)
        {
            var state = !available ? ArtworkProgressState.Unavailable :
                progress?.completed == true ? ArtworkProgressState.Completed :
                progress != null && progress.filledCells > 0 ? ArtworkProgressState.InProgress : ArtworkProgressState.NotStarted;
            var percentage = available ? Percent(progress) : 0;
            var caption = state == ArtworkProgressState.Completed ? WarmText.Get("library.completed") :
                state == ArtworkProgressState.InProgress ? WarmText.Format("library.inProgressPercent", percentage) :
                state == ArtworkProgressState.Unavailable ? WarmText.Get("library.comingSoon") : WarmText.Get("library.notStarted");
            var face = state == ArtworkProgressState.Completed ? YarnTheme.Hex(0xD8F8EA) :
                state == ArtworkProgressState.InProgress ? YarnTheme.Hex(0xFFE49A) :
                state == ArtworkProgressState.NotStarted ? YarnTheme.Hex(0xE4E7EB) : YarnTheme.Ivory;
            var ink = state == ArtworkProgressState.Completed ? YarnTheme.CompletedInk :
                state == ArtworkProgressState.NotStarted ? YarnTheme.Hex(0x515E6C) : YarnTheme.Ink;

            var artwork = viewport.Find("Art") as RectTransform;
            if (artwork != null) artwork.offsetMin = new Vector2(artwork.offsetMin.x, Height);
            var footer = FrameworkUI.Panel(viewport, "ArtworkStatus", face);
            footer.raycastTarget = false;
            footer.rectTransform.anchorMin = Vector2.zero;
            footer.rectTransform.anchorMax = Vector2.right;
            footer.rectTransform.offsetMin = Vector2.zero;
            footer.rectTransform.offsetMax = new Vector2(0, Height);
            var badge = footer.gameObject.AddComponent<ArtworkStatusBadge>();
            badge.LevelId = levelId; badge.State = state; badge.Percentage = percentage; badge.Caption = caption;

            var content = new GameObject("StatusContent", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(footer.transform, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
            content.anchoredPosition = Vector2.zero;
            var label = FrameworkUI.Label(content, caption, 33, 0, 0, 1, 1, ink, TextAnchor.MiddleCenter, true);
            label.gameObject.name = "StatusLabel";
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var width = label.preferredWidth + 32;
            content.sizeDelta = new Vector2(width, Height);
            FrameworkUI.Place(label.rectTransform, 32 / width, 0, (width - 32) / width, 1);
            if (state == ArtworkProgressState.Unavailable)
            {
                FrameworkUI.Place(label.rectTransform, 0, 0, 1, 1);
                return badge;
            }
            var kind = state == ArtworkProgressState.Completed ? YarnIconKind.Check :
                state == ArtworkProgressState.InProgress ? YarnIconKind.Yarn : YarnIconKind.Play;
            var icon = FrameworkUI.Icon(content, kind, 0, .18f, 24 / width, .64f, ink);
            icon.FitToRect = true;
            return badge;
        }
    }
}
