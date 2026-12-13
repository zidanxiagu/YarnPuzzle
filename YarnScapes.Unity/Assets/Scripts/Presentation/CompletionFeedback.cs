using System;
using System.Runtime.InteropServices;
using UnityEngine;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CompletionFeedback : MonoBehaviour
    {
        public const float RewardTime = 2.77f;
        private const float Duration = 4.60f;
        private AudioSource voice;
        private bool running, audible, rewardPassed;
        public bool IsPlaying => voice != null && voice.isPlaying;
        // Requests in this run. The OS independently decides whether the hardware fires.
        public int TouchRequests { get; private set; }
#if UNITY_IOS && !UNITY_EDITOR
        private bool prepared;
        [DllImport("__Internal")] private static extern int WovenSystemReducesMotion();
        [DllImport("__Internal")] private static extern void WovenCompletionTouch(int phase);
#elif UNITY_ANDROID && !UNITY_EDITOR
        private volatile int sequence;
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendObject(IntPtr target, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern byte SendBool(IntPtr target, IntPtr selector);
#endif

        // A color is complete at its last stitch. A short touch does not depend
        // on music, the settlement animation or the reduce-motion preference.
        public void ColorCompleted(AppSettings settings)
        {
            if (!isActiveAndEnabled || settings.hapticsDisabled) return;
            RequestTouch(colorComplete: true);
        }

        // Read once when entering a settlement. Android's animator preference is a
        // platform query, not a per-frame animation input.
        public static bool SystemReducedMotion
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return WovenSystemReducesMotion() != 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var api = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        if (api.GetStatic<int>("SDK_INT") >= 26)
                            using (var animator = new AndroidJavaClass("android.animation.ValueAnimator"))
                                return !animator.CallStatic<bool>("areAnimatorsEnabled");
                    }
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                    using (var settings = new AndroidJavaClass("android.provider.Settings$Global"))
                        return settings.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) <= 0;
                }
                catch (AndroidJavaException) { return false; }
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                var workspace = SendObject(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace"));
                return workspace != IntPtr.Zero && SendBool(workspace, sel_registerName("accessibilityDisplayShouldReduceMotion")) != 0;
#else
                return false;
#endif
            }
        }

        public void Begin(bool soundEnabled, bool reducedMotion)
        {
            Stop();
            TouchRequests = 0;
            if (reducedMotion) return;
            running = true;
            rewardPassed = false;
            SetAudible(soundEnabled, 0);
        }

        public void Tick(float elapsed, bool soundEnabled, bool hapticsEnabled, bool reducedMotion)
        {
            if (!running) return;
            if (reducedMotion || elapsed >= Duration) { Stop(); return; }
            SetAudible(soundEnabled, elapsed);
            if (rewardPassed) return;
#if UNITY_IOS && !UNITY_EDITOR
            if (hapticsEnabled && !prepared && elapsed >= RewardTime - .20f && elapsed < RewardTime)
            {
                WovenCompletionTouch(1);
                prepared = true;
            }
#endif
            if (elapsed < RewardTime) return;
            rewardPassed = true;
            if (hapticsEnabled) RequestTouch(colorComplete: false);
        }

        private void RequestTouch(bool colorComplete)
        {
            TouchRequests++;
#if UNITY_IOS && !UNITY_EDITOR
            WovenCompletionTouch(colorComplete ? 3 : 2);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidTouch(colorComplete);
#endif
        }

        private void SetAudible(bool enabled, float elapsed)
        {
            if (enabled == audible) return;
            audible = enabled;
            if (!enabled) { if (voice != null) voice.Stop(); return; }
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = voice.loop = false;
                voice.spatialBlend = 0;
                voice.volume = 1;
                voice.clip = Resources.Load<AudioClip>("Audio/woven_finish");
            }
            if (voice.clip == null) return;
            voice.timeSamples = Mathf.Clamp(Mathf.RoundToInt(elapsed * voice.clip.frequency), 0, voice.clip.samples - 1);
            voice.Play();
        }

        public void Stop()
        {
            running = audible = false;
            if (voice != null) voice.Stop();
#if UNITY_IOS && !UNITY_EDITOR
            if (prepared) WovenCompletionTouch(0);
            prepared = false;
#elif UNITY_ANDROID && !UNITY_EDITOR
            sequence++;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void AndroidTouch(bool colorComplete)
        {
            int ticket = sequence;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        if (ticket != sequence) return;
                        try
                        {
                            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                            using (var current = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                            using (var window = current.Call<AndroidJavaObject>("getWindow"))
                            using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                            using (var api = new AndroidJavaClass("android.os.Build$VERSION"))
                            using (var feedback = new AndroidJavaClass("android.view.HapticFeedbackConstants"))
                            {
                                string kind = !colorComplete && api.GetStatic<int>("SDK_INT") >= 30 ? "CONFIRM" : "CLOCK_TICK";
                                if (view.Call<bool>("hasWindowFocus"))
                                    view.Call<bool>("performHapticFeedback", feedback.GetStatic<int>(kind));
                            }
                        }
                        catch (AndroidJavaException) { /* Activity stopped before this UI event. */ }
                    }));
            }
            catch (AndroidJavaException) { /* No attached activity to receive haptics. */ }
        }
#endif
        private void OnApplicationPause(bool paused) { if (paused) Stop(); }
        private void OnDisable() { Stop(); }
    }
}
