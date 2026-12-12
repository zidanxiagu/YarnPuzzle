#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && (DEVELOPMENT_BUILD || YARNSCAPES_LOCAL_FONT_PREVIEW))
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Use CoreText's PostScript face selection. A family-name request through Unity's text
    // backend can silently return Regular for a SemiBold request. All rendered ink is transient.
    internal static class LocalBaskerville
    {
        private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const string CT = "/System/Library/Frameworks/CoreText.framework/CoreText";
        private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        private const string SystemLib = "/usr/lib/libSystem.B.dylib";
        private static readonly IntPtr TextFramework = dlopen(CT, 1);
        private static readonly IntPtr FontKey = AttributeKey("kCTFontAttributeName");
        private static readonly IntPtr KernKey = AttributeKey("kCTKernAttributeName");
        private static readonly bool[] AvailableFaces = { CheckFace(false), CheckFace(true) };
        private static readonly Font[] LayoutFonts = new Font[2];

        internal static string Face(bool semibold) => semibold ? "Baskerville-SemiBold" : "Baskerville";
        internal static bool Available(bool semibold) => AvailableFaces[semibold ? 1 : 0];

        internal static Font LayoutFont(bool semibold)
        {
            int i = semibold ? 1 : 0;
            if (!Available(semibold)) return WarmLibraryFonts.Rubik(semibold ? 700 : 500);
            if (!LayoutFonts[i])
                LayoutFonts[i] = Font.CreateDynamicFontFromOSFont(new[] {Face(semibold), "Baskerville"}, 64);
            return LayoutFonts[i] ? LayoutFonts[i] : WarmLibraryFonts.Rubik(semibold ? 700 : 500);
        }

        private static IntPtr AttributeKey(string symbol)
        {
            var address = TextFramework == IntPtr.Zero ? IntPtr.Zero : dlsym(TextFramework, symbol);
            return address == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(address);
        }

        private static IntPtr StringValue(string value) =>
            CFStringCreateWithCharacters(IntPtr.Zero, value, value.Length);

        private static bool CheckFace(bool semibold)
        {
            var desired = StringValue(Face(semibold));
            var font = CTFontCreateWithName(desired, 24, IntPtr.Zero);
            var found = font == IntPtr.Zero ? IntPtr.Zero : CTFontCopyPostScriptName(font);
            bool exact = found != IntPtr.Zero && CFEqual(desired, found) && FontKey != IntPtr.Zero && KernKey != IntPtr.Zero;
            Release(found); Release(font); Release(desired);
            return exact;
        }

        internal static bool Draw(Text label, bool semibold, float logicalSize, float tracking, int density, bool fitTitle)
        {
            if (!Available(semibold) || string.IsNullOrEmpty(label.text)) return false;
            var rect = label.rectTransform.rect;
            int w = Mathf.CeilToInt(rect.width), h = Mathf.CeilToInt(rect.height);
            if (w <= 0 || h <= 0 || w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize) return false;
            var fontName = StringValue(Face(semibold));
            var font = CTFontCreateWithName(fontName, logicalSize * density, IntPtr.Zero);
            var text = StringValue(label.text);
            var attributed = CFAttributedStringCreateMutable(IntPtr.Zero, 0);
            double kern = tracking * density;
            var spacing = CFNumberCreate(IntPtr.Zero, 13, ref kern); // kCFNumberDoubleType
            byte[] alpha;
            var pin = default(GCHandle);
            var context = IntPtr.Zero;
            var typesetter = IntPtr.Zero;
            var lines = new List<IntPtr>();
            try
            {
                if (font == IntPtr.Zero) return false;
                var all = new Range(0, label.text.Length);
                CFAttributedStringReplaceString(attributed, new Range(0, 0), text);
                CFAttributedStringSetAttribute(attributed, all, FontKey, font);
                CFAttributedStringSetAttribute(attributed, all, KernKey, spacing);
                typesetter = CTTypesetterCreateWithAttributedString(attributed);
                if (typesetter == IntPtr.Zero) return false;
                double ascent = CTFontGetAscent(font), descent = CTFontGetDescent(font);
                double lineHeight = Math.Max(1, ascent + descent);
                int maxLines = fitTitle ? int.MaxValue : Math.Max(1, (int)Math.Round(h / lineHeight));
                for (int start = 0; start < label.text.Length && lines.Count < maxLines;)
                {
                    int length = maxLines == 1 ? label.text.Length :
                        (int)CTTypesetterSuggestLineBreak(typesetter,start,w);
                    if (length <= 0) length = (int)CTTypesetterSuggestClusterBreak(typesetter,start,w);
                    if (length <= 0) length = System.Globalization.StringInfo.GetNextTextElement(label.text,start).Length;
                    lines.Add(CTTypesetterCreateLine(typesetter, new Range(start, length)));
                    start += length;
                }
                if (fitTitle && lines.Count > 1)
                    h = Math.Max(h,(int)Math.Ceiling(lines.Count * lineHeight));
                if (h > SystemInfo.maxTextureSize) return false;
                alpha = new byte[w*h];
                pin = GCHandle.Alloc(alpha, GCHandleType.Pinned);
                context = CGBitmapContextCreate(pin.AddrOfPinnedObject(), w, h, 8, w, IntPtr.Zero, 7); // alpha only
                if (context == IntPtr.Zero) return false;
                if (fitTitle && lines.Count > 1)
                    label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
                double baseline = (h - lines.Count * lineHeight) * .5 + descent + (lines.Count - 1) * lineHeight;
                foreach (var line in lines)
                {
                    double advance = CTLineGetTypographicBounds(line, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    int alignment = (int)label.alignment % 3;
                    double x = alignment == 2 ? w - advance : alignment == 1 ? (w - advance) * .5 : 0;
                    CGContextSetTextPosition(context, x, baseline);
                    CTLineDraw(line, context);
                    baseline -= lineHeight;
                }
            }
            finally
            {
                foreach (var line in lines) Release(line);
                Release(typesetter);
                if (context != IntPtr.Zero) CGContextRelease(context);
                if (pin.IsAllocated) pin.Free();
                Release(spacing); Release(attributed); Release(text); Release(font); Release(fontName);
            }

            var pixels = new Color32[alpha.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, alpha[i]);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) {
                name = Face(semibold) + " / " + label.text, filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var ink = new GameObject("LocalHeadingInk", typeof(RectTransform), typeof(WarmPreviewHeadingInk))
                .GetComponent<WarmPreviewHeadingInk>();
            var inkRect = ink.rectTransform;
            inkRect.SetParent(label.transform, false);
            ink.gameObject.layer = label.gameObject.layer;
            inkRect.anchorMin = Vector2.zero; inkRect.anchorMax = Vector2.one;
            inkRect.offsetMin = inkRect.offsetMax = Vector2.zero;
            ink.uvRect = new Rect(0, 1, 1, -1); // CoreGraphics supplies rows from the top.
            ink.texture = texture; ink.color = label.color; ink.raycastTarget = false;
            var hidden = label.color; hidden.a = 0; label.color = hidden;
            return true;
        }

        private static void Release(IntPtr value) { if (value != IntPtr.Zero) CFRelease(value); }
        [StructLayout(LayoutKind.Sequential)] private struct Range
        {
            internal long location, length;
            internal Range(long start, long count) { location = start; length = count; }
        }
        [DllImport(SystemLib)] private static extern IntPtr dlopen(string path, int mode);
        [DllImport(SystemLib)] private static extern IntPtr dlsym(IntPtr handle, string symbol);
        [DllImport(CF)] private static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator, [MarshalAs(UnmanagedType.LPWStr)]string text, long length);
        [DllImport(CF)] private static extern void CFRelease(IntPtr value);
        [DllImport(CF)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CFEqual(IntPtr a, IntPtr b);
        [DllImport(CF)] private static extern IntPtr CFNumberCreate(IntPtr allocator, long kind, ref double value);
        [DllImport(CF)] private static extern IntPtr CFAttributedStringCreateMutable(IntPtr allocator, long capacity);
        [DllImport(CF)] private static extern void CFAttributedStringReplaceString(IntPtr value, Range range, IntPtr text);
        [DllImport(CF)] private static extern void CFAttributedStringSetAttribute(IntPtr value, Range range, IntPtr key, IntPtr item);
        [DllImport(CT)] private static extern IntPtr CTFontCreateWithName(IntPtr name, double size, IntPtr matrix);
        [DllImport(CT)] private static extern IntPtr CTFontCopyPostScriptName(IntPtr font);
        [DllImport(CT)] private static extern double CTFontGetAscent(IntPtr font);
        [DllImport(CT)] private static extern double CTFontGetDescent(IntPtr font);
        [DllImport(CT)] private static extern IntPtr CTTypesetterCreateWithAttributedString(IntPtr text);
        [DllImport(CT)] private static extern long CTTypesetterSuggestLineBreak(IntPtr typesetter, long index, double width);
        [DllImport(CT)] private static extern long CTTypesetterSuggestClusterBreak(IntPtr typesetter, long index, double width);
        [DllImport(CT)] private static extern IntPtr CTTypesetterCreateLine(IntPtr typesetter, Range range);
        [DllImport(CT)] private static extern double CTLineGetTypographicBounds(IntPtr line, IntPtr ascent, IntPtr descent, IntPtr leading);
        [DllImport(CT)] private static extern void CTLineDraw(IntPtr line, IntPtr context);
        [DllImport(CG)] private static extern IntPtr CGBitmapContextCreate(IntPtr pixels, long width, long height, long bpc, long stride, IntPtr colorSpace, uint bitmapInfo);
        [DllImport(CG)] private static extern void CGContextSetTextPosition(IntPtr context, double x, double y);
        [DllImport(CG)] private static extern void CGContextRelease(IntPtr context);
    }
}
#endif
