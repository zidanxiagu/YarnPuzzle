using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    [DisallowMultipleComponent]
    public sealed class WarmLibraryNavLabel : MonoBehaviour
    {
        private Text caption;

        public void Bind(Text label, bool selected)
        {
            caption = label;
            caption.font = WarmLibraryFonts.Rubik(700);
            caption.fontStyle = FontStyle.Normal;
            SetSelected(selected);
        }

        public void SetSelected(bool selected)
        {
            caption.color = selected ? WarmUI.Green : WarmUI.Muted;
        }
    }
}
