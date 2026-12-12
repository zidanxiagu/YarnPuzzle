using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

namespace YarnScapes.Presentation
{
    internal static class WarmLibraryDisplay
    {
        internal static float LogicalScale()
        {
#if UNITY_IOS && !UNITY_EDITOR
            var screen = SendObject(objc_getClass("UIScreen"), sel_registerName("mainScreen"));
            if (screen != IntPtr.Zero)
            {
                double scale = SendNumber(screen, sel_registerName("scale"));
                if (scale > 0) return (float)scale;
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var resources = activity.Call<AndroidJavaObject>("getResources"))
            using (var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics"))
            {
                float density = metrics.Get<float>("density");
                if (density > 0) return density;
            }
#endif
            return PreviewScale(Screen.width, Screen.height);
        }

        // A desktop window or Game View has render pixels but no target device density.
        // Choose a phone/tablet density from the render target, independent of editor zoom,
        // the desktop monitor and which tab constructed this Canvas.
        private static float PreviewScale(int width, int height)
        {
            int shortEdge = Mathf.Min(width, height);
            if (shortEdge <= 0) return 1;
            float aspect = (float)shortEdge / Mathf.Max(width, height);
            float tablet = Mathf.InverseLerp(.60f, .75f, aspect);
            float referenceWidth = Mathf.Lerp(390, 700, tablet);
            float minWidth = Mathf.Lerp(320, 520, tablet);
            float maxWidth = Mathf.Lerp(440, 920, tablet);

            float idealScale = shortEdge / referenceWidth;
            float integerScale = Mathf.Max(1, Mathf.RoundToInt(idealScale));
            float logicalWidth = shortEdge / integerScale;
            // Keep integral densities for common presets, and fit odd or small windows
            // to the reference width when neither adjacent density has a usable width.
            return logicalWidth >= minWidth && logicalWidth <= maxWidth ? integerScale : idealScale;
        }

#if UNITY_IOS && !UNITY_EDITOR
        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern IntPtr SendObject(IntPtr obj, IntPtr selector);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern double SendNumber(IntPtr obj, IntPtr selector);
#endif
    }
}
