#if UNITY_STANDALONE
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using WeaveKit.Unity;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    // Offline proof, only under --approved-warm-output <empty folder> --b2-feedback.
    // Record the native mix only on this game listener, with per-frame playback times.
    public sealed partial class ApprovedWarmCapture
    {
        private IEnumerator RunFeedbackFilm()
        {
            yield return Await(()=>UnityEngine.Rendering.SplashScreen.isFinished,"splash");
            yield return SizeForReview(new Vector2Int(390,844));
            yield return Settled();
            var level = new ResourcesLevelRepository().Load(Sunflower);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--full-mix") >= 0)
            {
                yield return RecordFullMix(level);
                yield break;
            }
            Seed(level,false);
            app.Progress.Settings.musicEnabled=false;
            // Leave just the upper petal of color 4 for the second take.
            var worked=app.Progress.Get(Sunflower).filledIndices.Union(Enumerable.Range(0,level.cells.Length)
                .Where(i=>level.cells[i]==3 && !(i/level.width<10 && i%level.width>=17 && i%level.width<=22))).ToArray();
            app.Progress.SaveLevel(level,worked.Length,false,worked);
            app.OpenLevel(Sunflower);
            yield return Await(()=>Reachable("Color_1"),"spools");
            yield return Settled();
            var board=FindObjectOfType<PixelBoardRenderer>();
            var view=board.GetComponentInParent<BoardViewportInput>();
            var anchor=RectTransformUtility.WorldToScreenPoint(null,board.Rect.TransformPoint(
                Rect.NormalizedToPoint(board.Rect.rect,new Vector2(.605f,.797f))));
            view.ZoomAt(2.4f,anchor);
            yield return new WaitForSecondsRealtime(.45f);
            yield return FilmStitches(board,"petal",7*board.Width+25,false);
            view.Fit();
            yield return UseVisible("Color_4");
            yield return new WaitForSecondsRealtime(.4f);
            yield return FilmStitches(board,"color",4*board.Width+19,true);
            yield return UseVisible("BackHome");
        }

        // Exercise all six audible cues with the normal game controls and one
        // continuous listener capture, including the transition to settlement.
        private IEnumerator RecordFullMix(YarnScapes.Core.LevelDefinition level)
        {
            int single=7*level.width+25, petal=4*level.width+19;
            var worked=Enumerable.Range(0,level.cells.Length)
                .Where(i=>level.cells[i]>=0 && level.cells[i]!=level.emptyCellValue && i!=single &&
                    !(level.cells[i]==3 && i/level.width<10 && i%level.width>=17 && i%level.width<=22)).ToArray();
            app.Progress.Settings.musicEnabled=app.Progress.Settings.soundEnabled=true;
            app.Progress.SaveLevel(level,worked.Length,false,worked,-1);
            app.OpenLevel(Sunflower);
            yield return Await(()=>Reachable("Color_1"),"spools");
            yield return Settled();
            var board=FindObjectOfType<PixelBoardRenderer>();
            var music=app.Game.GetComponent<AudioSource>();
            yield return Await(()=>music.isPlaying,"music");
            var mix=FindObjectOfType<AudioListener>().gameObject.AddComponent<GameMix>();
            try
            {
                // Start at the same bar even when loading times differ between builds.
                music.timeSamples=0;
                Debug.Log("Full mix "+Application.buildGUID+" "+AudioSettings.outputSampleRate+"Hz");
                yield return new WaitForSecondsRealtime(.90f);
                yield return UseVisible("Color_1");
                yield return new WaitForSecondsRealtime(.55f);
                TapBoard(board,petal);
                if (board.IsFilling) throw new InvalidOperationException("Mismatch started weaving");
                yield return new WaitForSecondsRealtime(.65f);
                TapBoard(board,single);
                yield return Await(()=>!board.IsFilling && board.Remaining(0)==0,"single stitch");
                yield return new WaitForSecondsRealtime(.84f);
                yield return UseVisible("Color_4");
                yield return new WaitForSecondsRealtime(.52f);
                TapBoard(board,petal);
                yield return Await(()=>FindObjectOfType<CompletionSequence>()!=null,"completion");
                var result=FindObjectOfType<CompletionSequence>();
                yield return Await(()=>result.GetComponent<CompletionFeedback>().IsPlaying,"settlement sound");
                yield return Await(()=>!result.IsPlaying,"settlement tail");
                yield return new WaitForSecondsRealtime(.18f);
                if (music.isPlaying || result.GetComponent<CompletionFeedback>().IsPlaying)
                    throw new InvalidOperationException("Unexpected audio after settlement");
                mix.Save(Path.Combine(Output,"mix.f32"));
            }
            finally { Destroy(mix); }
        }

        private sealed class GameMix : MonoBehaviour
        {
            private readonly float[] pcm = new float[96000*16*2];
            private volatile int written;
            public int Channels { get; private set; }
            public double StartDsp { get; private set; }
            private void OnAudioFilterRead(float[] data,int channels)
            {
                int pos=written;
                if(pos==0) { Channels=channels; StartDsp=AudioSettings.dspTime; }
                if(pos+data.Length>pcm.Length)return;
                Array.Copy(data,0,pcm,pos,data.Length);
                written=pos+data.Length;
            }
            public void Save(string path)
            {
                var bytes=new byte[written*sizeof(float)];
                Buffer.BlockCopy(pcm,0,bytes,0,bytes.Length);
                File.WriteAllBytes(path,bytes);
                Debug.Log("Game mix "+path+" "+Channels+" channels, start="+StartDsp.ToString("F6",CultureInfo.InvariantCulture)+
                    " samples="+bytes.Length/sizeof(float));
            }
        }

        private IEnumerator FilmStitches(PixelBoardRenderer board,string scene,int seed,bool last)
        {
            var yarn=SpoolButtons()[board.SelectedColor].GetComponentInChildren<WoundSpoolGraphic>();
            var feedback=board.GetComponentInParent<CompletionFeedback>();
            var cells=board.ConnectedRoute(seed,board.SelectedColor);
            int before=board.FilledCount;
            string stem=Path.Combine(Output,scene);
            Debug.Log("Film "+scene+" "+Application.buildGUID+" "+AudioSettings.outputSampleRate+"Hz "+AudioSettings.speakerMode+
                " cells "+string.Join(",",cells));
            var endFrame=new WaitForEndOfFrame();
            double settled=-1;
            var listener=FindObjectOfType<AudioListener>();
            var mix=listener.gameObject.AddComponent<GameMix>();
            yield return new WaitForSecondsRealtime(.12f);
            try
            {
                using(var frames=File.Create(stem+".raw"))
                using(var data=File.CreateText(stem+".csv"))
                {
                    data.WriteLine("frame,time,filled,tilt,sheen,haptics,spool,dsp");
                    yield return endFrame;
                    double origin=Time.unscaledTimeAsDouble;
                    bool tapped=false, wrongTap=false;
                    byte[] pixels=null;
                    for (int n=0;n<1200;n++)
                    {
                        double time=Time.unscaledTimeAsDouble-origin;
                        if(!last && !wrongTap && time>=.35)
                        {
                            TapBoard(board,4*board.Width+19);
                            if (board.IsFilling || board.FilledCount!=before)
                                throw new InvalidOperationException("Wrong area modified the board");
                            Debug.Log("Mismatch at "+time.ToString("F5",CultureInfo.InvariantCulture));
                            wrongTap=true;
                        }
                        if(!tapped && time>=(last ? .4 : 1.26)) { TapBoard(board,seed); tapped=true; }
                        yield return endFrame;
                        double dsp=AudioSettings.dspTime;
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        var raw=image.GetRawTextureData<byte>();
                        if(n==0)
                        {
                            pixels=new byte[raw.Length];
                            Debug.Log("Frame format "+image.format+" "+image.width+"x"+image.height);
                        }
                        raw.CopyTo(pixels);
                        frames.Write(pixels,0,pixels.Length);
                        Destroy(image);
                        data.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1:F5},{2},{3:F4},{4},{5},{6},{7:F6}",
                            n,Time.unscaledTimeAsDouble-origin,board.FilledCount,Mathf.DeltaAngle(0,yarn.rectTransform.localEulerAngles.z),
                            board.ArtworkView.IsFinishingRegion?1:0,feedback.TouchRequests,board.SelectedColor+1,dsp));
                        if(settled<0 && board.FilledCount>before && !board.IsFilling) settled=time;
                        if(settled>=0 && time>=settled+1.08)break;
                    }
                }
                mix.Save(stem+".f32");
            }
            finally { Destroy(mix); }
            if(settled<0 || board.FilledCount!=before+cells.Count || feedback.TouchRequests!=(last?1:0) ||
                !SelectionMatches(board,last?0:1) || board.ArtworkView.IsFinishingRegion)
                throw new InvalidOperationException("Unexpected feedback for "+scene);
        }
    }
}
#endif
