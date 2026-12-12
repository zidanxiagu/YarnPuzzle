using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
        private static readonly bool ControlPolishReview = Array.IndexOf(Environment.GetCommandLineArgs(),"--warm-control-review") >= 0;

        [Serializable] private sealed class ControlBounds
        {
            public string id;
            public Rect pixels;
            public bool button,reachable;
        }

        [Serializable] private sealed class ScreenControls
        {
            public string captureSHA256,buildGUID,page;
            public int width,height;
            public ControlBounds[] controls;
        }

        private static void SaveControlBounds(string stem,Frame frame)
        {
            var objects = new List<GameObject>();
            foreach (var btn in FindObjectsOfType<Button>())
                objects.Add(btn.gameObject);
            foreach (var id in new[]{"BrandYarn","BrandName","SettingsIcon","DialogBody"})
            {
                var found=GameObject.Find(id);
                if (found && !objects.Contains(found)) objects.Add(found);
            }
            var entries=new List<ControlBounds>();
            foreach (var go in objects.OrderBy(item=>item.name,StringComparer.Ordinal))
            {
                var rect=go.GetComponent<RectTransform>();
                if (!rect || !rect.GetComponentInParent<Canvas>()) continue;
                var screen=ScreenRect(rect);
                if (screen.width<1 || screen.height<1 || !screen.Overlaps(new Rect(0,0,Screen.width,Screen.height))) continue;
                var btn=go.GetComponent<Button>();
                entries.Add(new ControlBounds {id=go.name,
                    pixels=new Rect(screen.xMin,Screen.height-screen.yMax,screen.width,screen.height),
                    button=btn,reachable=btn && btn.IsInteractable() && FindHit(btn,out _,out _)});
            }
            var metadata=new ScreenControls{captureSHA256=frame.sha256,buildGUID=frame.buildGUID,page=frame.page,
                width=frame.pixelWidth,height=frame.pixelHeight,controls=entries.ToArray()};
            File.WriteAllText(stem+".controls.json",JsonUtility.ToJson(metadata,true));
        }

        private IEnumerator UseSettingsGear(string id,string check)
        {
            if(!ControlPolishReview){yield return UseVisible(id);yield break;}
            var button=GameObject.Find(id)?.GetComponent<Button>();
            if (!button) throw new InvalidOperationException("Missing "+id);
            Canvas.ForceUpdateCanvases();
            var bounds=ScreenRect(button.GetComponent<RectTransform>());
            float scale=button.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            var point=new Vector2(bounds.xMin+scale,bounds.center.y);
            var pointer=new PointerEventData(EventSystem.current){position=point,pressPosition=point,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer,hits);
            bool hit=hits.Count>0 && hits[0].gameObject.GetComponentInParent<Button>()==button;
            Record(check,hit,"left edge +1 canvas unit | bounds="+bounds+" | point="+point+" | canvasScale="+scale);
            pointer.pointerPressRaycast=hits[0];pointer.pointerCurrentRaycast=hits[0];
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return Settled();
            yield return new WaitForEndOfFrame();
        }

        private IEnumerator CheckHomeGearRoundTrip(string id)
        {
            var tab=app.Tab;var last=app.Progress.LastLevelId;var completed=app.ShowingCompleted;int listed=app.ListedPlayableCount;
            yield return UseSettingsGear("OpenSettings",id+"-edge");
            Record(id+"-open",app.ScreenState==AppScreen.Settings && Reachable("SettingsBack"),app.ScreenState.ToString());
            yield return UseVisible("SettingsBack");
            Record(id+"-return",app.ScreenState==AppScreen.Home && app.Tab==tab && app.ListedPlayableCount==listed &&
                app.ShowingCompleted==completed && app.Progress.LastLevelId==last,app.Tab+" / "+listed+" / "+last);
        }
    }
}
