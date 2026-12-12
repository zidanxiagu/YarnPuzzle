using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    // Runs Bootstrap in a genuine fixed-resolution Editor Game View without changing OS DPI or rendering to a substitute camera.
    [InitializeOnLoad]
    public static class LibraryTabGameViewProof
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        private static readonly Assembly EditorAssembly=typeof(EditorWindow).Assembly;
        private static readonly Type GameView=EditorAssembly.GetType("UnityEditor.GameView");
        private static readonly Type SizeType=EditorAssembly.GetType("UnityEditor.GameViewSize");
        private static object sizeGroup;
        private static int customIndex=-1;
        private static EditorWindow window;
        private static int originalIndex=-1;
        static LibraryTabGameViewProof()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--library-tab-proof")<0)return;
            LibraryTabReturnProbe.SetGameViewSize=SetSize;
            LibraryTabReturnProbe.FinishEditor=Finish;
        }

        public static void Run()
        {
            if(AssetDatabase.IsAssetImportWorkerProcess())return;
            EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity",OpenSceneMode.Single);
            window=EditorWindow.GetWindow(GameView);
            window.Show();window.Focus();
            EditorApplication.EnterPlaymode();
        }

        private static void SetSize(int width,int height)
        {
            if(!window) window=EditorWindow.GetWindow(GameView);
            window.Focus();
            var idx=GameView.GetProperty("selectedSizeIndex",Flags);
            if(originalIndex<0)originalIndex=(int)idx.GetValue(window);
            if(sizeGroup==null)
            {
                var sizesType=EditorAssembly.GetType("UnityEditor.GameViewSizes");
                var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
                var groupType=EditorAssembly.GetType("UnityEditor.GameViewSizeGroupType");
                sizeGroup=sizesType.GetMethod("GetGroup",Flags).Invoke(sizes,new[]{Enum.Parse(groupType,"Standalone")});
            }
            var group=sizeGroup.GetType();
            int count=(int)group.GetMethod("GetTotalCount",Flags).Invoke(sizeGroup,null);
            int desired=-1;
            for(int i=0;i<count;i++)
            {
                var size=group.GetMethod("GetGameViewSize",Flags).Invoke(sizeGroup,new object[]{i});
                if((int)SizeType.GetProperty("width",Flags).GetValue(size)==width &&
                   (int)SizeType.GetProperty("height",Flags).GetValue(size)==height &&
                   string.Equals(SizeType.GetProperty("sizeType",Flags).GetValue(size).ToString(),"FixedResolution"))
                {desired=i;break;}
            }
            if(desired<0)
            {
                // Keep a single in-memory entry, never save the user's GameViewSizes preferences.
                var type=EditorAssembly.GetType("UnityEditor.GameViewSizeType");
                if(customIndex<0)
                {
                    var size=Activator.CreateInstance(SizeType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
                        new object[]{Enum.Parse(type,"FixedResolution"),width,height,"Yarn capture"},null);
                    group.GetMethod("AddCustomSize",Flags).Invoke(sizeGroup,new[]{size});
                    customIndex=count;
                }
                else
                {
                    var size=group.GetMethod("GetGameViewSize",Flags).Invoke(sizeGroup,new object[]{customIndex});
                    SizeType.GetProperty("width",Flags).SetValue(size,width);
                    SizeType.GetProperty("height",Flags).SetValue(size,height);
                }
                desired=customIndex;
            }
            idx.SetValue(window,desired);
            window.Repaint();
            Debug.Log("TAB_RETURN_GAME_VIEW "+width+"x"+height+" editorPixelsPerPoint="+EditorGUIUtility.pixelsPerPoint);
        }

        private static void Finish(int code)
        {
            if(window && originalIndex>=0)GameView.GetProperty("selectedSizeIndex",Flags).SetValue(window,originalIndex);
            if(customIndex>=0)
                sizeGroup.GetType().GetMethod("RemoveCustomSize",Flags).Invoke(sizeGroup,new object[]{customIndex});
            EditorApplication.Exit(code);
        }
    }
}
