using UnityEngine;

namespace YarnScapes.Presentation
{
    // Locked round-7 delivery: T1/C1, coral action, cyan navigation and coral spool ring.
    public static class YarnTheme
    {
        public static readonly Color Ink = Hex(0x08194C);
        public static readonly Color Muted = Hex(0x52718E);
        public static readonly Color Sky = Hex(0xDFF3FF);
        public static readonly Color Paper = Hex(0xF8FCFF);
        public static readonly Color GalleryBackground = Hex(0xF6F3ED);
        public static readonly Color Border = Hex(0xB5DDF3);
        public static readonly Color Coral = Hex(0xF66B55);
        public static readonly Color CoralBase = Hex(0xB8342C);
        public static readonly Color Destructive = Hex(0xA22928);
        public static readonly Color CompletedInk = Hex(0x087B5A);
        public static readonly Color Ivory = Hex(0xFFF7E6);
        public static readonly Color Honey = Hex(0xFFC847);
        public static readonly Color HoneyBase = Hex(0xD39218);
        public static readonly Color Teal = Hex(0x09B4C9);
        public static readonly Color Selected = Hex(0x00AFDA);
        public static readonly Color SelectedBase = Hex(0x008EBA);
        public static readonly Color HoneyTint = Hex(0xFFF0BE);
        private static Font medium, bold,semiBold;
        public static Font Body => medium != null ? medium : medium = Resources.Load<Font>("Fonts/Fredoka-Medium") ?? Resources.Load<Font>("Fonts/Rubik-Medium");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Fonts/Fredoka-Bold") ?? Resources.Load<Font>("Fonts/Rubik-Bold");
        public static Font Weight(int value) => value>=700?Bold:value<=500?Body:semiBold!=null?semiBold:semiBold=Resources.Load<Font>("Fonts/Fredoka-SemiBold");
        public static Color Hex(uint rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1);
    }
}
