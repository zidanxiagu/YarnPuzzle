using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Rubik's unhinted advances in 1/1000 em for U+0020..007E, middle dot and
    // multiplication sign. Use the same fractional layout for measuring and drawing
    // so the row of variable-width tabs doesn't drift at different pixel densities.
    internal sealed class B2Label : Text
    {
        private static readonly ushort[] Regular = {
            245,245,374,697,618,761,694,218,339,339,446,622,249,484,252,482,635,428,587,601,621,594,603,513,636,
            593,256,271,492,570,491,531,832,670,668,666,689,606,584,681,714,273,634,601,563,794,695,677,642,677,
            655,622,579,701,655,801,633,647,600,326,481,326,432,748,337,552,595,552,595,560,385,597,609,242,254,
            516,243,889,606,574,596,596,380,510,391,602,554,802,539,552,509,368,233,368,560,330,559,
        };
        private static readonly ushort[] Medium = {
            229,268,413,691,643,784,718,230,361,361,445,614,264,481,268,508,657,463,619,630,652,620,627,543,656,
            617,274,286,504,568,504,564,838,693,686,684,703,622,601,700,729,299,652,632,580,811,707,695,659,695,
            673,642,605,713,674,816,662,664,625,354,507,354,448,742,367,571,613,571,613,577,414,616,629,264,279,
            550,265,902,624,592,614,614,417,532,429,621,574,820,564,574,531,397,249,397,557,330,581,
        };
        private static readonly ushort[] Bold = {
            213,291,452,686,668,807,742,243,384,384,445,607,278,477,284,534,680,497,650,659,683,646,651,573,677,
            641,292,300,517,566,516,597,845,716,704,702,716,639,618,720,745,324,671,663,597,828,719,712,676,712,
            691,663,630,725,693,831,690,681,650,383,533,383,464,736,398,590,631,590,631,594,443,634,650,286,303,
            585,286,916,643,611,631,631,454,553,467,641,595,838,588,597,553,425,265,425,554,330,602,
        };
        internal float Size, Tracking;
        internal int Weight;

        private static float Advance(char c, float size, int weight)
        {
            int index = c == '·' ? 95 : c == '×' ? 96 : (c >= ' ' && c <= '~' ? c - ' ' : -1);
            if (index < 0) return size;
            var table = weight >= 600 ? Bold : weight >= 500 ? Medium : Regular;
            return table[index] * .001f * size;
        }

        internal static float Measure(string value, float size, int weight, float tracking)
        {
            float width = 0;
            foreach (char c in value) width += Advance(c,size,weight) + tracking;
            return width;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);
            // Keep Unity's glyphs, atlas rebuilds and fallback for other scripts.
            var chars = cachedTextGenerator.characters;
            if (Size <= 0 || string.IsNullOrEmpty(text) || chars.Count < text.Length ||
                cachedTextGenerator.lineCount != 1) return;
            // The text generator retains whitespace in the character array, but UGUI
            // can elide its zero-area quads from the mesh.
            int glyphs = 0;
            foreach (char c in text)
            {
                if (c < ' ' || (c > '~' && c != '·' && c != '×')) return;
                if (c != ' ') ++glyphs;
            }
            bool skipSpaces = mesh.currentVertCount == 4*glyphs;
            if (!skipSpaces && mesh.currentVertCount != 4*text.Length) return;
            float scale = pixelsPerUnit;
            float original = (chars[text.Length-1].cursorPos.x + chars[text.Length-1].charWidth - chars[0].cursorPos.x) / scale;
            float delta = (original-Measure(text,Size,Weight,Tracking)) * ((int)alignment % 3) * .5f;
            float desired = 0;
            int at = 0;
            var vertex = new UIVertex();
            for (int i=0; i<text.Length; ++i)
            {
                float dx = desired + delta - (chars[i].cursorPos.x-chars[0].cursorPos.x)/scale;
                desired += Advance(text[i],Size,Weight) + Tracking;
                if (skipSpaces && text[i]==' ') continue;
                for (int j=at; j<at+4; ++j)
                {
                    mesh.PopulateUIVertex(ref vertex,j);
                    vertex.position.x += dx;
                    mesh.SetUIVertex(vertex,j);
                }
                at += 4;
            }
        }
    }
}
