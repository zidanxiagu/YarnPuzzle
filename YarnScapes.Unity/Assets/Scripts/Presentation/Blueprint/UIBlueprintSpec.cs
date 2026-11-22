using System;
using System.Linq;
using UnityEngine;

namespace YarnScapes.Presentation.Blueprint
{
    [Serializable] public sealed class UIBlueprintSpec
    {
        public int schemaVersion, width, height, strictPixelTolerance;
        public string id, coordinateSystem, layoutStatus, fontStatus, fitPolicy;
        public UIArtRequirement[] assets;
        public UIPageSpec[] pages;
        public static UIBlueprintSpec Load() => JsonUtility.FromJson<UIBlueprintSpec>(Resources.Load<TextAsset>("UIBlueprint/t1c1-v1").text);
        public UIPageSpec Page(string id) => pages.First(x => x.id == id);
        public UIArtRequirement Asset(string id) => assets.FirstOrDefault(x => x.id == id);
    }
    [Serializable] public sealed class UIArtRequirement
    {
        public string id, kind, status, resource, notes;
        public string[] states;
    }
    [Serializable] public sealed class UIPageSpec
    {
        public string id, referenceAsset, referenceSha256, referenceStatus, fixture;
        public UINodeSpec[] nodes;
    }
    [Serializable] public sealed class UINodeSpec
    {
        public string id, kind, parent, asset, text, action, style, align;
        public float[] rect, labelRect;
        public int fontSize;
        public Rect Bounds => new Rect(rect[0], rect[1], rect[2], rect[3]);
    }
    [Serializable] public sealed class UINodeMeasurement
    {
        public string id;
        public float[] rect;
    }
}
