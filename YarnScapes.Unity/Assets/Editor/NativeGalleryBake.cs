using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using WeaveKit.Unity;
using YarnScapes.Core;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    // Complete colored artwork, rendered by the live game's geometry/materials.
    // No neutral-light overlay, resizing-dependent stitch pitch or AI redraw.
    public static class NativeGalleryBake
    {
        public const string Folder="Library/YarnScapes/LegacyNativeGallery";
        private const string Archive = "Design/Archive/RetiredGallery";
        internal static string ChartPath(string id) => Path.Combine(Archive, "Levels", id + ".json");
        internal static LevelDefinition ArchivedLevel(string id) => JsonUtility.FromJson<LevelDefinition>(File.ReadAllText(ChartPath(id)));
        private static string[] ArchivedIds() => JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(Archive, "NativeGallery/manifest.json")))
            .entries.Select(entry => entry.level).ToArray();
        private static Queue<string> pending;
        private static Action finished;
        private static string fingerprint;
        private static int completed,total;
        private static bool sampleOnly;
        private static readonly List<Entry> entries=new List<Entry>();
        private static string Hash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
        private static string Fingerprint()
        {
            var paths=ArchivedIds().Select(ChartPath).Concat(Directory.GetFiles("Packages/com.weavekit.runtime/Runtime/Resources/WeaveKit/Wool","*.*").Where(p=>p.EndsWith(".shader")||p.EndsWith(".cginc")||p.EndsWith(".png"))).Concat(new[]{
                "Assets/Editor/NativeGalleryBake.cs","Assets/Scripts/Presentation/CozyYarnPalette.cs","Assets/Scripts/Presentation/YarnScapesComposition.cs",
                "Packages/com.weavekit.runtime/Runtime/Unity/PlushYarnBoard.cs"}).OrderBy(p=>p);
            return Hash(Encoding.UTF8.GetBytes(string.Join("\n",paths.Select(p=>p+":"+Hash(File.ReadAllBytes(p))))));
        }
        public static bool Ready()
        {
            var path=Folder+"/manifest.json";if(!File.Exists(path))return false;
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
            return manifest!=null&&manifest.fingerprint==Fingerprint()&&ArchivedIds().All(id=>File.Exists(Folder+"/"+id+".png"));
        }
        [MenuItem("YarnScapes/Legacy Material Studies/Preview Archived Native Knit")]
        public static void Preview()
        {
            Start(null);sampleOnly=true;
            pending=new Queue<string>(new[]{"level_326863","level_326861","level_326859","level_326844"});total=pending.Count;
        }
        public static void Start(Action continuation)
        {
            if(pending!=null)throw new InvalidOperationException("Native thumbnail baking is already running.");
            Directory.CreateDirectory(Folder);
            pending=new Queue<string>(ArchivedIds());
            sampleOnly=false;total=pending.Count;completed=0;entries.Clear();finished=continuation;fingerprint=Fingerprint();
            EditorApplication.update+=Next;
        }
        private static void Next()
        {
            try
            {
                if(pending.Count==0)
                {
                    if(!sampleOnly)File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(new Manifest{fingerprint=fingerprint,entries=entries.ToArray()},true));
                    pending=null;EditorApplication.update-=Next;EditorUtility.ClearProgressBar();
                    var callback=finished;finished=null;EditorApplication.delayCall+=()=>callback?.Invoke();return;
                }
                var id=pending.Dequeue();EditorUtility.DisplayProgressBar("Native wool thumbnails",id,completed/(float)total);
                var level=ArchivedLevel(id);
                var scene=EditorSceneManager.NewPreviewScene();
                var host=new GameObject("NativeGalleryBake_"+id,typeof(RectTransform),typeof(PlushYarnBoard));
                SceneManager.MoveGameObjectToScene(host,scene);
                try
                {
                    var board=host.GetComponent<PlushYarnBoard>();
                    board.Initialize(YarnScapesComposition.Grid(level),YarnScapesComposition.Palette(level),YarnScapesComposition.WoolAssets());
                    for(var i=0;i<level.cells.Length;i++)if(level.cells[i]>=0)board.Fill(i,false);
                    var image=board.CaptureTexture(1536);
                    if(sampleOnly)board.SaveFrontProof(Folder+"/"+id+"-macro.png",4,1024);
                    var path=Folder+"/"+id+".png";File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
                    entries.Add(new Entry{level=id,gridWidth=level.width,gridHeight=level.height,sourceSha256=Hash(File.ReadAllBytes(ChartPath(id))),pngSha256=Hash(File.ReadAllBytes(path))});
                }
                finally {UnityEngine.Object.DestroyImmediate(host);EditorSceneManager.ClosePreviewScene(scene);}
                completed++;
                File.WriteAllText(Folder+"/bake-progress.json",JsonUtility.ToJson(new Progress{completed=completed,total=total,current=id},true));
            }
            catch(Exception error)
            {
                pending=null;finished=null;EditorApplication.update-=Next;EditorUtility.ClearProgressBar();
                File.WriteAllText(Folder+"/bake-error.txt",error.ToString());Debug.LogException(error);
            }
        }
        [Serializable] private sealed class Progress {public int completed,total;public string current;}
        [Serializable] private sealed class Entry {public string level,sourceSha256,pngSha256;public int gridWidth,gridHeight;}
        [Serializable] private sealed class Manifest {public string fingerprint;public Entry[] entries;}
    }
}
