using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    public sealed partial class ApprovedWarmCapture
    {
        [Serializable] private sealed class MotionClip
        {
            public string button,buildGUID;
            public int width,height;
            public Rect buttonPixels;
            public float pressedAt,releasedAt;
            public List<float> frameTimes=new List<float>();
            public List<bool> transitioning=new List<bool>();
        }

        private IEnumerator RunMotionReview()
        {
            var levels = new ResourcesLevelRepository();
            Seed(levels.Load(CameraPiece),true);
            Seed(levels.Load(Sunflower),false);
            var size = new Vector2Int(390,844);
            yield return SizeForReview(size);
            yield return UseVisible("TabDaily");
            yield return UseVisible("TabLibrary");
            yield return FilmButton("tab","TabMy",true,() => app.ShowingCompleted);
            yield return FilmButton("filter","MyInProgress",true,() => !app.ShowingCompleted && app.ListedPlayableCount==1);
            yield return UseVisible("MyCompleted");
            yield return UseVisible(CardPrefix+CameraPiece);
            yield return FilmButton("open","ReplayArtwork",true,() => Reachable("DialogCancel"));
            yield return FilmButton("dismiss","DialogCancel",true,() => !GameObject.Find("DialogBody") && Reachable("ReplayArtwork"));
            yield return UseVisible("CompleteHome");
            yield return FilmButton("play","ContinueLast",true,() => app.Game && Reachable("Color_4"));
            var board = FindObjectOfType<PixelBoardRenderer>();
            int before = board.FilledCount;
            yield return FilmButton("spool","Color_4",false,() => board.SelectedColor==3 && board.FilledCount==before);
        }

        // Capture the rendered frames first. Encoding each one during the animation would
        // slow down the unscaled clock and skip the feedback we want to measure.
        private static IEnumerator FilmButton(string clip,string id,bool expectRoute,Func<bool> destination)
        {
            yield return ScrollToButton(id);
            var button = GameObject.Find(id).GetComponent<Button>();
            if (!FindHit(button,out var hit,out var ev))
                throw new InvalidOperationException("Could not hit "+id+" for "+clip);
            ev.pressPosition=ev.position;
            var metadata = new MotionClip { button=id,buildGUID=Application.buildGUID,width=Screen.width,height=Screen.height,
                buttonPixels=TopPixels(button.GetComponent<RectTransform>()) };
            var images = new List<Texture2D>();
            var folder = Path.Combine(Output,clip);
            Directory.CreateDirectory(folder);
            bool down=false,up=false,transitionSeen=false;
            double start=Time.realtimeSinceStartupAsDouble;
            try
            {
                while (true)
                {
                    yield return new WaitForEndOfFrame();
                    float t=(float)(Time.realtimeSinceStartupAsDouble-start);
                    images.Add(ScreenCapture.CaptureScreenshotAsTexture());
                    metadata.frameTimes.Add(t);
                    metadata.transitioning.Add(WarmTransitions.Busy);
                    transitionSeen |= WarmTransitions.Busy;
                    if (!down && t>=.12f)
                    {
                        down=true; metadata.pressedAt=t;
                        ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerDownHandler);
                    }
                    else if (down && !up && t>=metadata.pressedAt+.16f)
                    {
                        up=true; metadata.releasedAt=t;
                        ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerUpHandler);
                        ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerClickHandler);
                        transitionSeen |= WarmTransitions.Busy;
                    }
                    if (up && t>=metadata.releasedAt+.60f && !WarmTransitions.Busy) break;
                    if (t>5) throw new TimeoutException("Unfinished motion on "+id);
                }
                if ((expectRoute && !transitionSeen) || !destination())
                    throw new InvalidOperationException("Unexpected final state in "+clip+"; transition="+transitionSeen);
                for (int i=0;i<images.Count;i++)
                    File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".png"),images[i].EncodeToPNG());
                File.WriteAllText(Path.Combine(folder,"clip.json"),JsonUtility.ToJson(metadata,true));
            }
            finally { foreach (var frame in images) Destroy(frame); }
            yield return null;
        }
    }
}
