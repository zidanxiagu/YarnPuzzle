using UnityEngine;
using YarnScapes.Core;

namespace YarnScapes.Presentation
{
    // Original palette IDs remain intact. This is a display-only dye transform.
    public static class CozyYarnPalette
    {
        public static Color For(LevelDefinition level,int index)
        {
            var source=level.palette[index];
            return new Color(.035f+source.r*.965f,.035f+source.g*.965f,.035f+source.b*.965f,1);
        }
        // Shared by live wool, spool colors and gallery dyes. Preserve hue and
        // palette IDs; keep midtones bright and chromatic instead of mixing gray.
        public static Color Soft(Color color)
        {
            Color.RGBToHSV(color,out var hue,out var saturation,out var value);
            var chroma=1-Mathf.Pow(1-saturation,1.25f);
            var dyed=Color.HSVToRGB(hue,chroma,Mathf.Lerp(.16f,.98f,Mathf.Pow(value,.72f)));
            var neutral=Color.Lerp(new Color(.08f,.10f,.16f),new Color(.995f,.98f,.945f),Mathf.Pow(value,.85f));
            return Color.Lerp(neutral,dyed,Mathf.SmoothStep(0,1,saturation/.20f));
        }

        // Independent textile backdrops follow the reference's clear sky blue,
        // candy pink, spring green and sunny apricot, rather than dusty pastels.
        public static Color GalleryBackground(LevelDefinition level)
        {
            switch(level.levelId)
            {
                case "level_326863":return Rgb(0x36B4F5); // Rainbow Star: sky blue
                case "level_326861":return Rgb(0xFFBF54); // Cozy Cat: apricot
                case "level_326859":return Rgb(0xFF75B8); // Berry Scoop: candy pink
                case "level_326844":return Rgb(0x82DD2E); // Purple Bloom: spring green
                case "level_332201":return Rgb(0x28BDEE); // Autumn Harvest: cyan
                case "level_374985":return Rgb(0x48D5C3); // Toy Basket: mint
                case "level_325102":return Rgb(0x5ACBFF); // Wild Spirit: sky blue
                case "level_338372":return Rgb(0x75D52C); // Little Garden: grass
                case "level_305683":return Rgb(0xFF8BBE); // Candy Circle: pink
                case "level_374992":return Rgb(0x4955D8); // Pop Party: clear cobalt
            }
            var category=level.categories??string.Empty;
            if(category.Contains("Nature"))return Rgb(0x82DD2E);
            if(category.Contains("Food"))return Rgb(0xFF75B8);
            if(category.Contains("Cute"))return Rgb(0xFFBF54);
            if(category.Contains("Mandala")||category.Contains("Fantasy"))return Rgb(0x8A67EE);
            if(category.Contains("Festival"))return Rgb(0xFF9A55);
            return Rgb(0x36B4F5);
        }
        private static Color Rgb(uint rgb){return new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);}
    }
}
