using UnityEngine;

namespace YarnScapes.Presentation
{
    [RequireComponent(typeof(CanvasGroup))]
    internal sealed class WarmOverlayFade : MonoBehaviour
    {
        private CanvasGroup group;
        private float fraction;
        private bool closing,counted;

        internal static void Enter(GameObject panel,bool alreadyVisible=false)
        {
            // Reopening or replacing a dialog during dismissal must expose only the new controls.
            var host=panel.transform.parent;
            for(int i=host.childCount-1;i>=0;i--)
            {
                var previous=host.GetChild(i).GetComponent<WarmOverlayFade>();
                if (previous && previous.closing) previous.Remove();
            }
            var fade=panel.AddComponent<WarmOverlayFade>();
            fade.group=panel.GetComponent<CanvasGroup>();
            fade.group.alpha=fade.fraction=alreadyVisible?1:0;
            if (alreadyVisible) fade.enabled=false;
            else WarmTransitions.Track(ref fade.counted,true);
        }

        internal static void Dismiss(GameObject panel)
        {
            if (!panel) return;
            var fade=panel.GetComponent<WarmOverlayFade>();
            if (!fade) { panel.SetActive(false); Destroy(panel); return; }
            fade.closing=true;
            fade.group.interactable=false;
            fade.group.blocksRaycasts=false;
            WarmTransitions.Track(ref fade.counted,true);
            fade.enabled=true;
        }

        private void Update()
        {
            float step=Mathf.Min(Time.unscaledDeltaTime,.05f);
            fraction=Mathf.MoveTowards(fraction,closing?0:1,step/(closing?.09f:.13f));
            group.alpha=Mathf.SmoothStep(0,1,fraction);
            if (closing && fraction<=0) Remove();
            else if (!closing && fraction>=1) enabled=false;
        }

        private void Remove() { gameObject.SetActive(false); Destroy(gameObject); }
        private void OnDisable() => WarmTransitions.Track(ref counted,false);
    }
}
