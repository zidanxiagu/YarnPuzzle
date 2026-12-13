using System;
using UnityEngine;
using WeaveKit.Unity;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    // One continuous pull across all needles. A separate source lets a glint
    // ring out while another patch keeps weaving or the yarn fades to rest.
    public sealed class WeavingAudio : MonoBehaviour
    {
        private readonly float[] tension = new float[PixelBoardRenderer.MaxConcurrentRoutes];
        private AudioSource sweep, cues;
        private AudioClip glint, mismatch, pick;
        private AppSettings settings;
        private bool weaving, paused;
        private double lastGlint, lastMismatch, lastPick;

        public bool IsSweeping => sweep && sweep.isPlaying;
        public bool IsPlaying => IsSweeping || (cues && cues.isPlaying);

        public void Initialize(AppSettings preferences)
        {
            settings = preferences;
            sweep = Voice();
            sweep.loop = true;
            sweep.clip = Resources.Load<AudioClip>("Audio/yarn_sweep");
            cues = Voice();
            glint = Resources.Load<AudioClip>("Audio/stitch_glint");
            mismatch = Resources.Load<AudioClip>("Audio/stitch_mismatch");
            pick = Resources.Load<AudioClip>("Audio/spool_pick");
            ResetCueTimes();
        }

        private AudioSource Voice()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        private bool Audible => !paused && isActiveAndEnabled && settings != null && settings.soundEnabled;

        public void Begin()
        {
            if (!Audible || weaving || !sweep.clip) return;
            weaving = true;
            if (sweep.isPlaying) return;
            sweep.volume = 0;
            sweep.Play();
        }

        public void Pull(int slot, float phase)
        {
            tension[slot] = 4f * phase * (1f - phase);
        }

        public void ReleasePull(int slot) => tension[slot] = 0;

        public void End()
        {
            weaving = false;
            Array.Clear(tension, 0, tension.Length);
        }

        private void LateUpdate()
        {
            if (!IsSweeping) return;
            if (weaving)
            {
                float peak = 0;
                foreach (float pull in tension) peak = Mathf.Max(peak, pull);
                // Follow the longer first pulls. Blend rapid stitches into a
                // smooth pass instead of restarting a sound at every cell.
                float follow = 1 - Mathf.Exp(-Time.unscaledDeltaTime / .052f);
                sweep.volume = Mathf.Lerp(sweep.volume, .66f + .34f * peak, follow);
            }
            else
            {
                sweep.volume = Mathf.MoveTowards(sweep.volume, 0, Time.unscaledDeltaTime / .16f);
                if (sweep.volume <= 0) sweep.Stop();
            }
        }

        public void SelectSpool()
        {
            if (!weaving) Accent(pick, ref lastPick, .085);
        }

        public void WrongArea() => Accent(mismatch, ref lastMismatch, .235);

        // Coincident finishes share one shimmer. Closely spaced regions
        // each sound at their own visual onset, with softer overlapping tails.
        public void RegionFinished() => Accent(glint, ref lastGlint, .075);

        private void Accent(AudioClip clip, ref double previous, double interval)
        {
            if (!Audible || !clip) return;
            double now = Time.unscaledTimeAsDouble;
            double gap = now - previous;
            if (gap < interval) return;
            previous = now;
            // Only attenuate overlapping attacks. The glint's quiet tail
            // should not turn down the next region for its entire 700 ms.
            float overlap = Mathf.Clamp01((float)gap / (clip.length * .4f));
            cues.PlayOneShot(clip, Mathf.Lerp(.55f, 1f, overlap));
        }

        private void ResetCueTimes() => lastGlint = lastMismatch = lastPick = double.NegativeInfinity;

        public void Stop()
        {
            End();
            if (sweep) sweep.Stop();
            if (cues) cues.Stop();
            ResetCueTimes();
        }

        private void OnDisable() => Stop();
        public void SetPaused(bool value)
        {
            paused = value;
            if (value) Stop();
        }
    }
}
