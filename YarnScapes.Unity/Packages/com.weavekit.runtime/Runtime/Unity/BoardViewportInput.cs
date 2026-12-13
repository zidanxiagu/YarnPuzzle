using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace WeaveKit.Unity
{
    // One input surface owns the board; artwork never intercepts gestures.
    public sealed class BoardViewportInput : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private IBoardViewportTarget board;
        private ViewportSettings settings;
        private Camera eventCamera;
        private Canvas rootCanvas;
        private RectTransform viewport;
        private float fitScale = 1, zoom = 1;
        private bool dragged, pinching, returningToFit, waitingForRelease;
        private Vector2 lastSize, fittedSize;
        private int focusedCell = -1;
        private bool HasTarget => board != null && !(board is Object native && native == null) && board.Rect != null;
        public float Zoom => zoom;
        public bool IsPinching => pinching || Input.touchCount > 1;
        public bool NumbersVisible => HasTarget && settings != null && (board is IBoardNumberPolicy policy
            ? policy.NumbersVisibleAt(zoom, settings.NumberZoom) : zoom >= settings.NumberZoom);
        public Vector2 Pan => HasTarget ? board.Rect.anchoredPosition : Vector2.zero;

        public void Initialize(IBoardViewportTarget target, ViewportSettings options = null, Camera uiCamera = null)
        {
            board = target ?? throw new System.ArgumentNullException(nameof(target));
            settings = options ?? new ViewportSettings(); eventCamera = uiCamera;
            viewport = (RectTransform)transform;
            rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            CancelReturnToFit();
            Fit();
        }

        private void OnEnable() => waitingForRelease = Input.touchCount > 0;

        private void OnDisable() { dragged = pinching = false; }

        private void LateUpdate()
        {
            if (!HasTarget) return;
            if (viewport.rect.size != lastSize) RecalculateFit();
            if (waitingForRelease && Input.touchCount == 0) waitingForRelease = false;
            if (returningToFit || waitingForRelease) return;
            if (Input.touchCount == 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                Pinch(a.position,b.position,a.position-a.deltaPosition,b.position-b.deltaPosition);
            }
            else if (Input.touchCount == 0) pinching = false;
        }

        // Shared by touch input and interactive input adapters; both contacts are screen pixels.
        public void Pinch(Vector2 first, Vector2 second, Vector2 previousFirst, Vector2 previousSecond)
        {
            if (!isActiveAndEnabled || !HasTarget || returningToFit || waitingForRelease ||
                !RectTransformUtility.RectangleContainsScreenPoint(viewport, first, eventCamera) ||
                !RectTransformUtility.RectangleContainsScreenPoint(viewport, second, eventCamera)) return;
            float previous=Vector2.Distance(previousFirst,previousSecond);
            if (previous>1) ZoomAt(zoom*Vector2.Distance(first,second)/previous,(first+second)*.5f);
            pinching=dragged=true;
        }

        private void RecalculateFit()
        {
            var size = viewport.rect.size;
            var fraction = settings.FitFraction;
            fittedSize = Vector2.Scale(board.Rect.rect.size, new Vector2(
                fraction.x > 0 ? Mathf.Min(1,fraction.x) : 1,
                fraction.y > 0 ? Mathf.Min(1,fraction.y) : 1));
            var newScale = Mathf.Max(.01f, Mathf.Min((size.x - settings.Padding) / fittedSize.x,
                (size.y - settings.Padding) / fittedSize.y));
            // Preserve the cell at the viewport center when the safe area or window changes.
            if (lastSize != Vector2.zero && focusedCell < 0)
                board.Rect.anchoredPosition *= newScale / fitScale;
            lastSize = size;
            fitScale = newScale;
            ApplyScale();
            if (focusedCell >= 0) CenterFocusedCell();
        }

        public void Fit()
        {
            if (!HasTarget || returningToFit) return;
            focusedCell = -1;
            zoom = 1; board.Rect.anchoredPosition = Vector2.zero;
            RecalculateFit();
        }

        public IEnumerator ReturnToFit(float holdSeconds)
        {
            if (!HasTarget) yield break;
            returningToFit = true;
            focusedCell = -1;
            float startZoom = zoom;
            Vector2 startPan = Pan;

            if (startZoom != 1f || startPan != Vector2.zero)
            {
                float logZoom = Mathf.Log(startZoom);
                float duration = Mathf.Clamp(.55f + .2f * Mathf.Log(startZoom, 2f), .55f, 1.2f);
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    yield return null;
                    if (!returningToFit || !HasTarget) yield break;
                    elapsed = Mathf.Min(duration, elapsed + Mathf.Min(Time.unscaledDeltaTime, 1f / 15f));
                    float remaining = 1f - Mathf.SmoothStep(0f, 1f, elapsed / duration);
                    zoom = Mathf.Exp(logZoom * remaining);
                    // Recenter in board coordinates so the last stitch stays in view as the fabric recedes.
                    board.Rect.anchoredPosition = startPan * (remaining * zoom / startZoom);
                    ApplyScale();
                }
            }

            if (holdSeconds > 0f) yield return new WaitForSecondsRealtime(holdSeconds);
            returningToFit = false;
        }

        public void CancelReturnToFit() => returningToFit = false;

        public void ZoomBy(float multiplier)
        { if (HasTarget) ZoomAt(zoom * multiplier, RectTransformUtility.WorldToScreenPoint(eventCamera, viewport.TransformPoint(viewport.rect.center))); }
        public void ZoomAt(float value, Vector2 screenPoint)
        {
            if (!HasTarget || returningToFit) return;
            focusedCell = -1;
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screenPoint, eventCamera, out local);
            local -= viewport.rect.center;
            var old = zoom; zoom = Mathf.Clamp(value, 1, Mathf.Max(1, settings.MaxZoom));
            board.Rect.anchoredPosition = local - (local - board.Rect.anchoredPosition) * (zoom / old);
            ApplyScale();
        }
        public void FocusColor(int color)
        {
            if (!HasTarget || returningToFit) return;
            FocusCell(board.FindUnfilled(color));
        }
        public void FocusCell(int index)
        {
            if (!HasTarget || returningToFit || index < 0) return;
            focusedCell = index;
            zoom = Mathf.Clamp(Mathf.Max(zoom, settings.FocusZoom), 1, Mathf.Max(1, settings.MaxZoom));
            board.Rect.localScale = Vector3.one * (fitScale * zoom);
            CenterFocusedCell();
        }
        private void CenterFocusedCell()
        {
            var target = viewport.InverseTransformPoint(board.CellWorldPosition(focusedCell));
            var displacement = viewport.TransformVector((Vector3)viewport.rect.center - target);
            board.Rect.anchoredPosition += (Vector2)board.Rect.parent.InverseTransformVector(displacement);
            ApplyScale();
        }
        private void ApplyScale()
        {
            board.Rect.localScale = Vector3.one * (fitScale * zoom);
            // At zoom, permit the outermost cells to reach the viewport center.
            // Interpolate the extra room near Fit to avoid a snap when zooming out.
            var overscroll = Mathf.Clamp01((zoom - 1) / .25f);
            var extent = Vector2.Lerp(fittedSize,board.Rect.rect.size,overscroll);
            var half = (extent * (fitScale * zoom) - viewport.rect.size * (1 - overscroll)) * .5f;
            var p = board.Rect.anchoredPosition;
            p.x = Mathf.Clamp(p.x, -Mathf.Max(0, half.x), Mathf.Max(0, half.x));
            p.y = Mathf.Clamp(p.y, -Mathf.Max(0, half.y), Mathf.Max(0, half.y));
            board.Rect.anchoredPosition = p;
            if (zoom == 1 && settings.SnapFitToLogicalPixels && rootCanvas) SnapFitBounds();
            board.SetNumberVisibility(NumbersVisible);
            if (board is IBoardZoomFeedback feedback) feedback.SetViewZoom(zoom);
        }
        // Align the fitted artwork edges to logical canvas pixels before device scaling.
        // The board, number meshes and hit grid all inherit this transform.
        private void SnapFitBounds()
        {
            var target = board.Rect;
            var parent = (RectTransform)target.parent;
            var rect = target.rect;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(eventCamera, target.TransformPoint(rect.min));
            Vector2 b = RectTransformUtility.WorldToScreenPoint(eventCamera, target.TransformPoint(rect.max));
            Vector2 size = b - a;
            if (size.x < 1 || size.y < 1) return;
            float density = rootCanvas.scaleFactor;
            Vector2 Snap(Vector2 point) => new Vector2(
                Mathf.Floor(point.x / density + .5f) * density,
                Screen.height - Mathf.Floor((Screen.height - point.y) / density + .5f) * density);
            Vector2 min = Snap(a), max = Snap(b), output = max - min;
            if (output.x <= 0 || output.y <= 0) return;
            target.localScale = new Vector3(fitScale * output.x / size.x, fitScale * output.y / size.y, fitScale);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, (a + b) * .5f, eventCamera, out var before);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, (min + max) * .5f, eventCamera, out var after);
            target.anchoredPosition += after - before;
        }

        public void OnPointerDown(PointerEventData e) { dragged = pinching; }
        public void OnBeginDrag(PointerEventData e) { dragged = true; }
        public void OnDrag(PointerEventData e)
        {
            if (!HasTarget || returningToFit || waitingForRelease || IsPinching) return;
            focusedCell = -1;
            Vector2 now, before;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out now);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position - e.delta, e.pressEventCamera, out before);
            board.Rect.anchoredPosition += now - before; ApplyScale();
        }
        public void OnEndDrag(PointerEventData e) { }
        public void OnPointerClick(PointerEventData e)
        {
            if (!HasTarget || returningToFit || waitingForRelease || dragged || IsPinching || e.button != PointerEventData.InputButton.Left) return;
            if (e.clickCount == 2) ZoomAt(zoom < 2 ? settings.FocusZoom : 1, e.position);
            else board.ClickScreenPoint(e.position, e.pressEventCamera);
        }
        public void OnScroll(PointerEventData e)
        { if (HasTarget) ZoomAt(zoom * Mathf.Pow(settings.ScrollFactor, e.scrollDelta.y), e.position); }
    }
}
