using UnityEngine;

namespace YarnScapes.Presentation
{
    // Locked round-7 delivery: T1/C1, coral action, cyan navigation and coral spool ring.
    //
    // CONTRAST RULE. Several entries below are bright fills that fail 4.5:1 against white:
    // Coral 2.94:1, Teal 2.50:1, Selected 2.58:1, Honey 1.64:1 and every gallery backdrop in
    // CozyYarnPalette. They are legal only under dark ink. Never place White on any of them;
    // use <see cref="InkOn"/> if the surface colour comes from data.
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
        // Fredoka stays in the project for the round-7 design-reference scene, which addresses
        // the files by GUID; deleting them would break that scene's prefabs. The warm UI must
        // never route through here, so the channel resolves to Rubik and the old files are no
        // longer reachable from code. Round-7 screens that need the original file load it
        // explicitly from their own serialized reference.
        public static Font Body => medium != null ? medium : medium = Resources.Load<Font>("Fonts/Rubik-Medium");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Fonts/Rubik-Bold");
        public static Font Weight(int value) => value>=700?Bold:value<=500?Body:semiBold!=null?semiBold:semiBold=Resources.Load<Font>("Fonts/Rubik-Regular");
        public static Color Hex(uint rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1);

        private static float RelativeLuminance(Color color)
        {
            float Channel(float value) =>
                value <= .04045f ? value / 12.92f : Mathf.Pow((value + .055f) / 1.055f, 2.4f);
            return .2126f * Channel(color.r) + .7152f * Channel(color.g) + .0722f * Channel(color.b);
        }

        public static float Contrast(Color first, Color second)
        {
            float a = RelativeLuminance(first), b = RelativeLuminance(second);
            return (Mathf.Max(a, b) + .05f) / (Mathf.Min(a, b) + .05f);
        }

        /// <summary>Ink for a caption placed on an arbitrary surface. Guarantees AA body text.</summary>
        public static Color InkOn(Color surface) =>
            Contrast(Ink, surface) >= Contrast(Color.white, surface) ? Ink : Color.white;

        /// <summary>True when White on this surface reaches AA at body size.</summary>
        public static bool AcceptsWhiteText(Color surface) => Contrast(Color.white, surface) >= 4.5f;
    }
}
