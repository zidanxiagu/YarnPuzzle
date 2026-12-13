using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    // Native, individually bindable UGUI nodes. Reference images never enter this renderer.
    [ExecuteAlways]
    public sealed class UIBlueprintView : MonoBehaviour
    {
        public string pageId = "home";
        public RectTransform designRoot;
        public bool useSafeArea = true;
        [NonSerialized] public bool captureAtNativeSize;
        public event Action<string> ActionRequested;
        private readonly Dictionary<string, UIBlueprintNode> nodes = new Dictionary<string, UIBlueprintNode>();
        private UIBlueprintSpec spec;
        private void Start() { if (Application.isPlaying) Build(pageId); }

        public void Build(string page)
        {
            pageId = page; spec = UIBlueprintSpec.Load(); nodes.Clear();
            if (designRoot != null)
            {
                designRoot.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(designRoot.gameObject); else DestroyImmediate(designRoot.gameObject);
            }
            designRoot = NewRect("DesignFrame_941x1672", transform);
            designRoot.anchorMin = designRoot.anchorMax = new Vector2(.5f, .5f);
            designRoot.pivot = new Vector2(.5f, .5f);
            designRoot.sizeDelta = new Vector2(spec.width, spec.height);
            var pageSpec = spec.Page(page);
            foreach (var node in pageSpec.nodes)
            {
                var parent = string.IsNullOrEmpty(node.parent) ? designRoot : (RectTransform)nodes[node.parent].transform;
                var parentBounds = string.IsNullOrEmpty(node.parent) ? Rect.zero : pageSpec.nodes.First(x => x.id == node.parent).Bounds;
                var rect = NewRect(node.id, parent);
                Place(rect, node.Bounds, parentBounds.position);
                var tag = rect.gameObject.AddComponent<UIBlueprintNode>();
                tag.id = node.id; tag.asset = node.asset; tag.action = node.action; tag.role = node.kind;
                nodes.Add(node.id, tag);
                if (node.kind == "text") AddText(rect, node.text, node.fontSize, YarnTheme.Ink, node.align);
                else BuildVisual(rect, node);
                if (!string.IsNullOrEmpty(node.action))
                {
                    var button = rect.gameObject.AddComponent<Button>();
                    button.targetGraphic = rect.GetComponent<Graphic>();
                    var colors = button.colors; colors.pressedColor = new Color(.85f,.85f,.85f); button.colors = colors;
                    var skin=spec.Asset(node.asset);
                    if(skin!=null && rect.GetComponent<Image>().sprite!=null && skin.states!=null && skin.states.Length>0)
                    {
                        button.transition=Selectable.Transition.SpriteSwap;
                        button.spriteState=new SpriteState { pressedSprite=Resources.Load<Sprite>(skin.resource+"-pressed"),disabledSprite=Resources.Load<Sprite>(skin.resource+"-disabled") };
                    }
                    var action = node.action; button.onClick.AddListener(() => ActionRequested?.Invoke(action));
                    // The scaffold is a capture fixture, so it keeps its sprite transition and its
                    // captured geometry; only the ring and a readable name are added.
                    WarmUI.Prepare(button,null,node.text,motion:false,transition:null);
                }
            }
            Fit();
        }

        private void BuildVisual(RectTransform rect, UINodeSpec node)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = !string.IsNullOrEmpty(node.action);
            var requirement = spec.Asset(node.asset);
            var resource = requirement == null ? "" : requirement.resource + (requirement.kind == "atlas" ? "/" + node.text : "");
            var sprite = string.IsNullOrEmpty(resource) ? null : Resources.Load<Sprite>(resource);
            if (sprite != null)
            {
                image.sprite = sprite; image.color = Color.white;
                image.type = requirement.kind == "slicedSprite" ? Image.Type.Sliced : Image.Type.Simple;
            }
            else
            {
                // Deliberate placeholders are never marked as visual matches.
                image.color = node.id == "background" ? YarnTheme.Sky : node.style == "coral" ? YarnTheme.Coral : node.style == "cyan" ? YarnTheme.Selected : YarnTheme.Paper;
                if(node.style=="bare")image.color=Color.clear;
                if(node.style=="divider")image.color=YarnTheme.Border;
                if (node.kind == "image" || node.kind == "board" || node.kind == "spool")
                {
                    image.color = new Color(.80f,.88f,.94f,.75f);
                    if (node.id == "background") image.color = YarnTheme.Sky;
                    else AddText(rect, "[" + node.asset + (string.IsNullOrEmpty(node.text) ? "" : ":" + node.text) + "]", 18, YarnTheme.Muted, "center");
                }
                if (node.id != "background" && node.style!="bare" && node.style!="divider")
                {
                    var outline = rect.gameObject.AddComponent<Outline>(); outline.effectColor = YarnTheme.Border; outline.effectDistance = new Vector2(1,-1);
                }
            }
            if (node.kind == "progress")
            {
                var fill = NewRect("Fill", rect); fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(.68f,1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                var graphic = fill.gameObject.AddComponent<Image>(); graphic.color = YarnTheme.Teal; graphic.raycastTarget = false;
                var fillAsset = spec.Asset("progress-fill"); var fillSprite = Resources.Load<Sprite>(fillAsset.resource);
                if (fillSprite != null) { graphic.sprite = fillSprite; graphic.type = Image.Type.Sliced; graphic.color = Color.white; }
            }
            if (node.kind == "button" && !string.IsNullOrEmpty(node.text))
            {
                var text = AddText(rect, node.text, node.fontSize, node.style == "coral" ? YarnTheme.Ivory : node.style=="cyan"?Color.white:YarnTheme.Ink, node.align);
                if (node.labelRect != null && node.labelRect.Length == 4)
                    Place(text.rectTransform, new Rect(node.labelRect[0],node.labelRect[1],node.labelRect[2],node.labelRect[3]), node.Bounds.position);
            }
        }

        private Text AddText(RectTransform parent, string value, int size, Color color, string alignment)
        {
            var rect = NewRect("Label", parent); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            var fontAsset = spec.Asset("font-t1");
            text.font = Resources.Load<Font>(fontAsset.resource) ?? YarnTheme.Bold;
            text.fontSize = size; text.text = value;
            text.color = color; text.alignment = alignment == "left" ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            text.raycastTarget = false; text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent,false); return rect;
        }
        public static void Place(RectTransform rect, Rect bounds, Vector2 parentOrigin)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0,1); rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(bounds.x-parentOrigin.x, -(bounds.y-parentOrigin.y)); rect.sizeDelta = bounds.size;
        }
        public static float FitScale(Rect area, Vector2 designSize) => Mathf.Min(area.width/designSize.x, area.height/designSize.y);
        private void LateUpdate() { Fit(); }
        private void Fit()
        {
            if (designRoot == null) return;
            if (captureAtNativeSize)
            {
                designRoot.localScale = Vector3.one; designRoot.anchoredPosition = Vector2.zero; return;
            }
            var safe = useSafeArea ? Screen.safeArea : new Rect(0,0,Screen.width,Screen.height);
            designRoot.localScale = Vector3.one * FitScale(safe, new Vector2(941,1672));
            designRoot.anchoredPosition = safe.center - new Vector2(Screen.width*.5f,Screen.height*.5f);
        }
        private void EnsureNodes()
        {
            if (nodes.Count != 0) return;
            foreach (var node in GetComponentsInChildren<UIBlueprintNode>(true)) nodes[node.id] = node;
        }
        public RectTransform Slot(string id) { EnsureNodes(); return (RectTransform)nodes[id].transform; }
        public void SetText(string id, string value) => Slot(id).GetComponentInChildren<Text>().text = value;
        public void SetProgress(string id, float value)
        {
            var fill = Slot(id).Find("Fill") as RectTransform;
            if (fill == null) throw new ArgumentException("Not a progress slot: " + id);
            fill.anchorMax = new Vector2(Mathf.Clamp01(value),1);
        }
        // A board or spool renderer is mounted here, preserving the measured viewport.
        public void Mount(string id, RectTransform content)
        {
            var slot = Slot(id);
            foreach (Transform child in slot) child.gameObject.SetActive(false);
            var graphic = slot.GetComponent<Graphic>(); if (graphic != null) graphic.enabled = false;
            content.SetParent(slot,false); content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one; content.offsetMin = content.offsetMax = Vector2.zero;
        }
        public List<UINodeMeasurement> Measurements()
        {
            EnsureNodes(); var result = new List<UINodeMeasurement>(); var corners = new Vector3[4];
            foreach (var pair in nodes)
            {
                ((RectTransform)pair.Value.transform).GetWorldCorners(corners);
                var topLeft = designRoot.InverseTransformPoint(corners[1]);
                var bottomRight = designRoot.InverseTransformPoint(corners[3]);
                result.Add(new UINodeMeasurement { id=pair.Key, rect=new[]{topLeft.x+470.5f,836-topLeft.y,bottomRight.x-topLeft.x,topLeft.y-bottomRight.y} });
            }
            return result;
        }
    }
}
