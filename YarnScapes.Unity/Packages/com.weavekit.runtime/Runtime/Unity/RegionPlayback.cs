using System;
using System.Collections;
using UnityEngine;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    /// <summary>Unscaled Unity clock adapter. Disabling or resetting cancels without firing Completed.</summary>
    public sealed class RegionPlayback : MonoBehaviour
    {
        private FillSession session;
        private Coroutine routine;
        private int generation;
        private float stepSeconds;
        private bool knitStitches;
        public bool IsPlaying => routine != null;
        public int ColorIndex { get; private set; }
        public event Action<int> Started;
        public event Action<int> Reached;
        public event Action<int, float> StitchProgressed;
        public event Action<int> CellFilled;
        public event Action Completed;
        public event Action Cancelled;

        public void Initialize(FillSession target, float secondsPerStep = .045f, bool knitStitches = false)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (float.IsNaN(secondsPerStep) || float.IsInfinity(secondsPerStep) || secondsPerStep < 0)
                throw new ArgumentOutOfRangeException(nameof(secondsPerStep));
            Cancel(); session = target; stepSeconds = secondsPerStep;
            this.knitStitches = knitStitches;
        }
        public bool TryPlay(int index, int color)
        {
            if (!isActiveAndEnabled || session == null || IsPlaying || !session.TryStart(index, color)) return false;
            ColorIndex = color;
            routine = StartCoroutine(Play(index, ++generation)); return true;
        }
        private IEnumerator Play(int seed, int token)
        {
            yield return null;
            Started?.Invoke(seed);
            if (token != generation) yield break;
            if (knitStitches)
            {
                yield return PlayStitches(token);
                if (token != generation) yield break;
            }
            else
            {
                while (session.Advance(out var step))
                {
                    if (!NotifyCommitted(step, token)) yield break;
                    yield return new WaitForSecondsRealtime(stepSeconds);
                }
            }
            routine = null; Completed?.Invoke();
        }

        private IEnumerator PlayStitches(int token)
        {
            var total = session.RemainingSteps;
            // Give the first three stitches time to read. Larger regions then run
            // in courses, with about nine seconds of travel after the lead-in.
            var cruiseSeconds = Mathf.Min(stepSeconds * 1.8f, 9f / Mathf.Max(1, total - 3));
            var timeAvailable = 0f;
            var stitched = 0;
            var stepsThisFrame = 0;
            while (session.TryPeek(out var index))
            {
                if (!session.State.IsFilled(index))
                {
                    float duration;
                    switch (stitched)
                    {
                        case 0: duration = stepSeconds * 7; break;
                        case 1: duration = stepSeconds * 4.5f; break;
                        case 2: duration = stepSeconds * 3; break;
                        default: duration = cruiseSeconds; break;
                    }
                    StitchProgressed?.Invoke(index, 0f);
                    if (token != generation) yield break;
                    while (timeAvailable < duration)
                    {
                        if (timeAvailable > 0f)
                        {
                            StitchProgressed?.Invoke(index, timeAvailable / duration);
                            if (token != generation) yield break;
                        }
                        yield return null;
                        if (token != generation) yield break;
                        timeAvailable += Mathf.Min(Time.unscaledDeltaTime, .1f);
                        stepsThisFrame = 0;
                    }
                    timeAvailable -= duration;
                    StitchProgressed?.Invoke(index, 1f);
                    if (token != generation) yield break;
                    stitched++;
                }
                session.Advance(out var step);
                if (!NotifyCommitted(step, token)) yield break;
                // Bound per-frame UI work, also when callers request zero delay.
                if (++stepsThisFrame >= 8 && session.RemainingSteps > 0)
                {
                    yield return null;
                    if (token != generation) yield break;
                    timeAvailable = Mathf.Min(timeAvailable + Time.unscaledDeltaTime, .1f);
                    stepsThisFrame = 0;
                }
            }
            session.Cancel();
        }

        private bool NotifyCommitted(FillStep step, int token)
        {
            if (step.NewlyFilled) CellFilled?.Invoke(step.Index);
            if (token != generation) return false;
            Reached?.Invoke(step.Index);
            return token == generation;
        }
        public void Cancel()
        {
            var wasPlaying = IsPlaying;
            generation++;
            if (routine != null) StopCoroutine(routine);
            routine = null; session?.Cancel();
            if (wasPlaying) Cancelled?.Invoke();
        }
        private void OnDisable() => Cancel();
    }
}
