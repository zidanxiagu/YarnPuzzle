using UnityEngine;

namespace YarnScapes.Presentation
{
    // One owned voice follows region playback; stitches never enqueue long one-shots.
    public sealed class WeavingAudio : MonoBehaviour
    {
        private const float Volume = .55f, ReleaseSeconds = .06f;
        private AudioSource voice;
        private bool weaving;
        public bool IsPlaying => voice != null && voice.isPlaying;

        private void Awake()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = true;
            voice.spatialBlend = 0;
            voice.clip = Resources.Load<AudioClip>("Audio/thread_middle");
        }

        public void Begin(bool soundEnabled)
        {
            if (!soundEnabled || voice.clip == null) { Stop(); return; }
            weaving = true;
            voice.volume = Volume;
            if (!voice.isPlaying) voice.Play();
        }

        // A short release avoids an audio click and finishes inside the thread's visual fade.
        public void End() { weaving = false; }
        public void Stop()
        {
            weaving = false;
            if (voice != null) { voice.Stop(); voice.volume = 0; }
        }
        private void Update()
        {
            if (weaving || !IsPlaying) return;
            voice.volume = Mathf.MoveTowards(voice.volume, 0, Volume * Time.unscaledDeltaTime / ReleaseSeconds);
            if (voice.volume <= 0) voice.Stop();
        }
        private void OnDisable() { Stop(); }
        private void OnApplicationPause(bool paused) { if (paused) Stop(); }
    }
}
