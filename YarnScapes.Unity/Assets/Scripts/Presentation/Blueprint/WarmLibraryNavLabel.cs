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
            // Medium, not Bold. The footer used to out-weigh the page title; the selected
            // state is carried by colour, which is the approved signal anyway.
            caption.font = WarmLibraryFonts.Rubik(500);
            caption.fontStyle = FontStyle.Normal;
            SetSelected(selected);
        }

        public void SetSelected(bool selected)
        {
            caption.color = selected ? WarmUI.Green : WarmUI.Muted;
        }
    }
}
