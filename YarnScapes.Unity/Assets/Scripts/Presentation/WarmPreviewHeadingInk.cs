#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && (DEVELOPMENT_BUILD || YARNSCAPES_LOCAL_FONT_PREVIEW))
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal sealed class WarmPreviewHeadingInk : RawImage
    {
        protected override void OnDestroy()
        {
            if (texture) Destroy(texture);
            base.OnDestroy();
        }
    }
}
#endif
