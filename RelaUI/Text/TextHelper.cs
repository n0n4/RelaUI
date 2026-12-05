using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RelaUI.Components;
using System;
using System.Collections.Generic;
using System.Text;

namespace RelaUI.Text
{
    public static class TextHelper
    {
        public const string Tab = "    ";

        private static Dictionary<char, string> CharToString = new Dictionary<char, string>();
        private static Dictionary<char, Dictionary<char, string>> SurrogatesToString = new Dictionary<char, Dictionary<char, string>>();

        public static Tuple<int, int> GetSize(RelaFont font, RenderedText rendered, TextSettings settings)
        {
            string text = rendered.Render(font);
            if (font.IsDynamic)
            {
                if (settings != null && settings.Monospaced)
                {
                    return new Tuple<int, int>(text.Length * settings.MonospaceSize, (int)Math.Ceiling(font.DFont.MeasureString(text).Y));
                }
                return new Tuple<int, int>((int)Math.Ceiling(font.DFont.MeasureString(text).X), (int)Math.Ceiling(font.DFont.MeasureString(text).Y));
            }

            if (settings != null && settings.Monospaced)
            {
                return new Tuple<int, int>(text.Length * settings.MonospaceSize, (int)Math.Ceiling(font.SFont.MeasureString(text).Y));
            }
            return new Tuple<int, int>((int)Math.Ceiling(font.SFont.MeasureString(text).X), (int)Math.Ceiling(font.SFont.MeasureString(text).Y));
        }

        public static int GetWidth(RelaFont font, RenderedText rendered, TextSettings settings, int prevTabDistance = 0)
        {
            string text = rendered.Render(font);
            return GetWidth(font, text, settings, prevTabDistance);
        }
        public static int GetWidthUnsafe(RelaFont font, string text, TextSettings settings, int prevTabDistance = 0)
        {
            return GetWidth(font, text, settings, prevTabDistance);
        }
        private static int GetWidth(RelaFont font, string text, TextSettings settings, int prevTabDistance = 0)
        {
            if (settings != null && settings.Monospaced)
            {
                int sum = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\t')
                    {
                        sum += Draw.DetermineTabDistance((settings.TabWidth / settings.MonospaceSize) * settings.MonospaceSize, prevTabDistance + sum);
                    }
                    else
                    {
                        sum += settings.MonospaceSize;
                    }
                }
                return sum;// text.Length * settings.MonospaceSize;
            }
            if (text.Contains('\t'))
            {
                text = text.Replace("\t", Tab);
            }
            if (font.IsDynamic)
                return (int)Math.Ceiling(font.DFont.MeasureString(text).X);
            return (int)Math.Ceiling(font.SFont.MeasureString(text).X);
        }

        public static int GetWidthMultiStyles(RelaFont font, RenderedText rendered,
            List<TextSettings> settingsStyles, List<int> styleSwitchIndices, List<int> styleSwitchStyles, List<RelaFont> fonts,
            List<UIComponent> innerComponents, List<int> componentIndices, int? start = null, int? length = null)
        {
            string text = rendered.RenderMultiStyle(font, styleSwitchIndices, styleSwitchStyles, settingsStyles);
            return GetWidthMultiStylesUnsafe(font, text, settingsStyles, styleSwitchIndices, styleSwitchStyles, fonts,
                innerComponents, componentIndices, start, length);
        }

        public static int GetWidthMultiStylesUnsafe(RelaFont font, string text,
            List<TextSettings> settingsStyles, List<int> styleSwitchIndices, List<int> styleSwitchStyles, List<RelaFont> fonts,
            List<UIComponent> innerComponents, List<int> componentIndices, int? start = null, int? length = null)
        {
            int totalWidth = 0;
            int compNumber = 0;
            int nextCompIndex = -1;
            if (componentIndices != null && componentIndices.Count > 0)
                nextCompIndex = componentIndices[0];

            for (int styleIndex = 0; styleIndex < styleSwitchIndices.Count; styleIndex++)
            {
                int pos = styleSwitchIndices[styleIndex];
                if (start != null && pos < start)
                {
                    pos = start.Value;
                    if (styleIndex + 1 < styleSwitchIndices.Count && pos >= styleSwitchIndices[styleIndex + 1])
                        continue; // start pos is not in this styleswitch
                }
                if (pos >= text.Length)
                    continue; // skip this pos, it's out of bounds
                TextSettings settings = settingsStyles[styleSwitchStyles[styleIndex]];
                RelaFont subfont = fonts[styleSwitchStyles[styleIndex]];
                if (subfont == null || settings == null)
                    continue; // don't render null styles

                while (nextCompIndex == pos)
                {
                    // render internal components
                    UIComponent nextComp = innerComponents[compNumber];
                    totalWidth += nextComp.GetWidth();
                    compNumber++;
                    nextCompIndex = -1;
                    if (componentIndices.Count > compNumber)
                        nextCompIndex = componentIndices[compNumber];
                }

                string subtext = null;
                int nextpos = text.Length;
                if (styleIndex + 1 < styleSwitchIndices.Count)
                {
                    nextpos = styleSwitchIndices[styleIndex + 1];
                    if (nextpos >= text.Length)
                        nextpos = text.Length;
                }
                if (length != null)
                {
                    length -= (nextpos - pos);
                    if (length < 0)
                    {
                        nextpos += length.Value;
                    }
                }
                if (nextpos <= pos)
                    continue; // skip this pos, the next one is right on top of it

                subtext = text.Substring(pos, nextpos - pos);

                totalWidth += TextHelper.GetWidth(subfont, subtext, settings, totalWidth);
                if (length != null && length <= 0)
                    break;
            }
            return totalWidth;
        }

        public static int GetWidthMultiStyles(RelaFont font, RenderedText rendered,
            TextStyles styles, int? start = null, int? length = null)
        {
            return GetWidthMultiStyles(font, rendered, styles.Styles, styles.StyleSwitchIndices, styles.StyleSwitchStyles, styles.Fonts,
                styles.InnerComponents, styles.ComponentIndices, start, length);
        }

        public static int GetWidthMultiStylesUnsafe(RelaFont font, string text,
            TextStyles styles, int? start = null, int? length = null)
        {
            if (start == null && length == null)
                return GetWidthMultiStylesUnsafeCached(font, text, styles);

            return GetWidthMultiStylesUnsafe(font, text, styles.Styles, styles.StyleSwitchIndices, styles.StyleSwitchStyles, styles.Fonts,
                styles.InnerComponents, styles.ComponentIndices, start, length);
        }

        private static int GetWidthMultiStylesUnsafeCached(RelaFont font, string text, TextStyles styles)
        {
            List<string> chunks = styles.GetChunks(text);
            int totalWidth = 0;
            int compNumber = 0;
            int nextCompIndex = -1;
            if (styles.ComponentIndices != null && styles.ComponentIndices.Count > 0)
                nextCompIndex = styles.ComponentIndices[0];

            for (int styleIndex = 0; styleIndex < styles.StyleSwitchIndices.Count; styleIndex++)
            {
                int pos = styles.StyleSwitchIndices[styleIndex];
                if (pos >= text.Length)
                    continue;
                int style = styles.StyleSwitchStyles[styleIndex];
                TextSettings settings = styles.Styles[style];
                RelaFont subfont = styles.Fonts[style];
                if (subfont == null || settings == null)
                    continue;

                while (nextCompIndex == pos)
                {
                    UIComponent nextComp = styles.InnerComponents[compNumber];
                    totalWidth += nextComp.GetWidth();
                    compNumber++;
                    nextCompIndex = -1;
                    if (styles.ComponentIndices.Count > compNumber)
                        nextCompIndex = styles.ComponentIndices[compNumber];
                }

                string subtext = chunks[styleIndex];
                if (subtext == null)
                    continue;

                totalWidth += styles.GetChunkWidth(styleIndex, subfont, settings, totalWidth);
            }
            return totalWidth;
        }

        public static int GetHeight(RelaFont font, RenderedText rendered, TextSettings settings)
        {
            string text = rendered.Render(font);
            return GetHeight(font, text, settings);
        }
        private static int GetHeight(RelaFont font, string text, TextSettings settings)
        {
            if (font.IsDynamic)
                return (int)Math.Ceiling(font.DFont.MeasureString(text).Y);
            return (int)Math.Ceiling(font.SFont.MeasureString(text).Y);
        }

        public static int DetermineHeightFromWidth(RelaFont font, RenderedText rendered, TextSettings settings, int width, bool splitwords = false)
        {
            string text = rendered.Render(font);
            List<string> TextLines = FitToBox(font, rendered, width, 0, settings, splitwords);
            return TextLines.Count * GetHeight(font, text, settings);
        }

        public static string SanitizeString(SpriteFont font, string text)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (font.Characters.Contains(text[i]))
                    sb.Append(text[i]);
            }
            return sb.ToString();
        }

        public static char SanitizeChar(SpriteFont font, char c)
        {
            if (!font.Characters.Contains(c))
                return ' ';
            return c;
        }

        // TODO: this doesn't use the height at all, you need to manually remove the overflow lines afterwards
        // this should be refactored so that the height is an optional parameter and if it is passed in
        // it will automatically remove overflow lines
        public static List<string> FitToBox(RelaFont font, RenderedText render, int w, int h, TextSettings settings, bool splitwords = false)
        {
            string text = render.Render(font);
            List<string> outs = new List<string>();
            FitToBoxInternal(font, text, w, h, settings, null, outs, splitwords, null);
            return outs;
        }

        public static void FitToBox(RelaFont font, RenderedText render, int w, int h, TextSettings settings,
            List<string> output, bool splitwords = false)
        {
            string text = render.Render(font);
            FitToBoxInternal(font, text, w, h, settings, null, output, splitwords, null);
        }

        public static List<string> FitToBox(RelaFont font, RenderedText render, int w, int h, TextSettings settings,
            TextStyles styles, bool splitwords = false, List<int> lineStarts = null)
        {
            string text = render.Render(font);
            List<string> outs = new List<string>();
            FitToBoxInternal(font, text, w, h, settings, styles, outs, splitwords, lineStarts);
            return outs;
        }

        public static void FitToBox(RelaFont font, RenderedText render, int w, int h, TextSettings settings,
            TextStyles styles, List<string> output, bool splitwords = false, List<int> lineStarts = null)
        {
            string text = render.Render(font);
            FitToBoxInternal(font, text, w, h, settings, styles, output, splitwords, lineStarts);
        }

        public static void FitToBox(RelaFont font, string text, int w, int h, TextSettings settings,
            TextStyles styles, List<string> output, bool splitwords = false, List<int> lineStarts = null)
        {
            FitToBoxInternal(font, text, w, h, settings, styles, output, splitwords, lineStarts);
        }

        private static void FitToBoxInternal(RelaFont font, string text, int w, int h, TextSettings settings,
            TextStyles styles, List<string> outs, bool splitwords, List<int> lineStarts)
        {
            outs.Clear();
            lineStarts?.Clear();

            void AddLine(string line, int start)
            {
                outs.Add(line);
                lineStarts?.Add(start);
            }

            if (text.Length <= 1)
            {
                AddLine(text, 0);
                return;
            }
            int currentwidth = 0;
            int cstart = 0;
            int lastspace = 0;
            int c = 0;
            while (c < text.Length)
            {
                RelaFont charFont = font;
                TextSettings charSettings = settings;
                bool visible = true;
                if (styles != null)
                {
                    visible = styles.TryGetStyleAt(c, out charFont, out charSettings);
                }

                if (visible && text[c] == ' ')
                {
                    lastspace = c;
                }

                // note: high surrogate = start of a combined
                // low surrogate = end of a combined
                // don't check width for high surrogates alone
                // don't check width for low surrogates
                string check;
                int width = 0;
                if (visible && !char.IsLowSurrogate(text[c]))
                {
                    if (char.IsHighSurrogate(text[c]))
                    {
                        check = c + 1 < text.Length
                            ? GetSurrogatesToString(text[c], text[c + 1])
                            : GetCharToString(text[c]);
                    }
                    else
                    {
                        check = GetCharToString(text[c]);
                    }
                    if (check[0] == '\t')
                    {
                        width = GetWidth(charFont, Tab, charSettings, currentwidth);
                    }
                    else if (check[0] != '\n')
                    {
                        width = GetWidth(charFont, check, charSettings, currentwidth);
                    }
                }

                if (text[c] == '\n')
                {
                    // force new line
                    if (c - cstart <= 0) // case where you have two \n in a row
                        AddLine("", cstart);
                    else
                        AddLine(text.Substring(cstart, c - cstart), cstart);
                    cstart = c + 1;
                    currentwidth = 0;
                }
                else if (visible && currentwidth != 0 && currentwidth + width > w)
                {
                    // we're in excess, so we need to move to a new line
                    if (splitwords || lastspace <= cstart) // failsafe, if the word is too long split it anyways
                    {
                        int lineStart = cstart;
                        int breakEnd = c - 2;
                        if (breakEnd <= cstart)
                            breakEnd = c - 1;

                        // don't split a control sequence
                        if (styles != null)
                        {
                            while (breakEnd > cstart && !styles.IsVisibleAt(breakEnd - 1))
                                breakEnd--;
                        }
                        if (breakEnd <= cstart)
                            breakEnd = Math.Min(cstart + 1, text.Length);

                        string line = text.Substring(cstart, breakEnd - cstart);
                        cstart = breakEnd;
                        if (line.Length > 0 && line[line.Length - 1] != ' ')
                        {
                            line += "-";
                        }
                        AddLine(line, lineStart);

                        currentwidth = 0;
                        if (c - cstart > 0)
                        {
                            currentwidth = GetWidthStyled(font, text, cstart, c, settings, styles);
                        }
                    }
                    else
                    {
                        AddLine(text.Substring(cstart, lastspace - cstart), cstart);
                        cstart = lastspace + 1;
                        currentwidth = 0;
                        if (c - cstart > 0)
                        {
                            currentwidth = GetWidthStyled(font, text, cstart, c, settings, styles);
                        }
                    }
                }
                else
                {
                    currentwidth += width;
                }
                c++;
            }
            AddLine(text.Substring(cstart), cstart);
        }

        private static int GetCharWidth(RelaFont font, string text, int index, int end,
            TextSettings settings, TextStyles styles, int prevWidth)
        {
            RelaFont charFont = font;
            TextSettings charSettings = settings;
            if (styles != null && !styles.TryGetStyleAt(index, out charFont, out charSettings))
                return 0;
            if (char.IsLowSurrogate(text[index]))
                return 0;

            string check;
            if (char.IsHighSurrogate(text[index]))
            {
                check = index + 1 < end
                    ? GetSurrogatesToString(text[index], text[index + 1])
                    : GetCharToString(text[index]);
            }
            else
            {
                check = GetCharToString(text[index]);
            }

            if (check[0] == '\t')
                return GetWidth(charFont, Tab, charSettings, prevWidth);
            if (check[0] == '\n')
                return 0;
            return GetWidth(charFont, check, charSettings, prevWidth);
        }

        private static int GetWidthStyled(RelaFont font, string text, int start, int end,
            TextSettings settings, TextStyles styles)
        {
            int sum = 0;
            for (int i = start; i < end; i++)
            {
                sum += GetCharWidth(font, text, i, end, settings, styles, sum);
            }
            return sum;
        }

        public static string GetVisibleText(string text, TextStyles styles)
        {
            if (styles == null || string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsLowSurrogate(text[i])
                    && !styles.TryGetStyleAt(i, out _, out _))
                {
                    continue;
                }

                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        public static string TruncateToWidth(RelaFont font, string text, int width,
            TextSettings settings, TextStyles styles, string ellipsis = "...")
        {
            if (string.IsNullOrEmpty(text))
                return text;

            if (GetWidthStyled(font, text, 0, text.Length, settings, styles) <= width)
                return text;

            RelaFont ellipsisFont = font;
            TextSettings ellipsisSettings = settings;
            if (styles != null)
            {
                int lastVisible = text.Length - 1;
                while (lastVisible >= 0 && !styles.TryGetStyleAt(lastVisible, out _, out _))
                    lastVisible--;
                if (lastVisible >= 0)
                    styles.TryGetStyleAt(lastVisible, out ellipsisFont, out ellipsisSettings);
            }

            int ellipsisWidth = GetWidth(ellipsisFont, ellipsis, ellipsisSettings);
            int available = width - ellipsisWidth;
            if (available <= 0)
                return ellipsis;

            int FindEnd(int availableWidth)
            {
                int result = 0;
                int running = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    int charWidth = GetCharWidth(font, text, i, text.Length, settings, styles, running);
                    if (running + charWidth > availableWidth)
                        break;
                    running += charWidth;
                    result = i + 1;
                }
                return result;
            }

            int end = FindEnd(available);

            // the ellipsis gets the style at the cut point, so measure it with that style 
            if (styles != null && end > 0)
            {
                int styleIndex = end - 1;
                while (styleIndex >= 0 && !styles.TryGetStyleAt(styleIndex, out _, out _))
                    styleIndex--;
                if (styleIndex >= 0
                    && styles.TryGetStyleAt(styleIndex, out RelaFont refinedFont, out TextSettings refinedSettings))
                {
                    int refinedEllipsisWidth = GetWidth(refinedFont, ellipsis, refinedSettings);
                    if (refinedEllipsisWidth != ellipsisWidth)
                    {
                        ellipsisWidth = refinedEllipsisWidth;
                        available = width - ellipsisWidth;
                        if (available <= 0)
                            return ellipsis;
                        end = FindEnd(available);
                    }
                }
            }

            // don't cut a surrogate pair in half
            while (end > 0 && end < text.Length && char.IsLowSurrogate(text[end]))
                end--;

            // don't split a style control sequence
            if (styles != null)
            {
                while (end > 0 && !styles.IsVisibleAt(end - 1))
                    end--;
            }

            while (end > 0 && char.IsWhiteSpace(text[end - 1]))
                end--;

            if (end <= 0)
                return ellipsis;

            return text.Substring(0, end) + ellipsis;
        }

        public static string GetCharToString(char c)
        {
            if (CharToString.TryGetValue(c, out string result))
                return result;
            string converted = "" + c;
            CharToString.Add(c, converted);
            return converted;
        }

        public static string GetSurrogatesToString(char c1, char c2)
        {
            if (SurrogatesToString.TryGetValue(c1, out var dict))
            {
                if (dict.TryGetValue(c2, out string result))
                    return result;
                string combined = "" + c1 + c2;
                dict.Add(c2, combined);
                return combined;
            }

            string c1c2 = "" + c1 + c2;
            Dictionary<char, string> newDict = new Dictionary<char, string>();
            newDict.Add(c2, c1c2);
            SurrogatesToString.Add(c1, newDict);
            return c1c2;
        }

        public static Dictionary<EFontWeight, string> FontWeightNames = new Dictionary<EFontWeight, string>()
        {
            { EFontWeight.Thin, "Thin" },
            { EFontWeight.Light, "Light" },
            { EFontWeight.ExtraLight, "ExtraLight" },
            { EFontWeight.Medium, "Medium" },
            { EFontWeight.Regular, "Regular" },
            { EFontWeight.SemiBold, "SemiBold" },
            { EFontWeight.Bold, "Bold" },
            { EFontWeight.ExtraBold, "ExtraBold" },
            { EFontWeight.Black, "Black" }
        };

        public static Dictionary<EFontWeight, string> FontWeightItalicNames = new Dictionary<EFontWeight, string>()
        {
            { EFontWeight.Thin, "ThinItalic" },
            { EFontWeight.Light, "LightItalic" },
            { EFontWeight.ExtraLight, "ExtraLightItalic" },
            { EFontWeight.Medium, "MediumItalic" },
            { EFontWeight.Regular, "Italic" },
            { EFontWeight.SemiBold, "SemiBoldItalic" },
            { EFontWeight.Bold, "BoldItalic" },
            { EFontWeight.ExtraBold, "ExtraBoldItalic" },
            { EFontWeight.Black, "BlackItalic" }
        };

        public static RelaFont GetBestFont(RelaFont font, TextSettings settings) 
        {
            return GetBestFont(font, settings.FontTypeOverride, settings.Italic, settings.Weight);
        }
        public static RelaFont GetBestFont(RelaFont font, string fontOverride, bool italic, EFontWeight weight)
        {
            if (fontOverride != null && font.RelatedFonts.TryGetValue(fontOverride, out RelaFont foundFont))
                return foundFont;

            string suffix;
            if (italic)
            {
                suffix = FontWeightItalicNames[weight];
                if (weight != EFontWeight.Regular)
                {
                    suffix = FontWeightNames[weight] + suffix;
                }
            }
            else
                suffix = FontWeightNames[weight];

            if (font.RelatedFonts.TryGetValue(suffix, out foundFont))
                return foundFont;

            // try again, smudging to Light or Bold
            if (weight == EFontWeight.Thin || weight == EFontWeight.ExtraLight)
            {
                if (italic)
                    suffix = FontWeightItalicNames[EFontWeight.Light];
                else
                    suffix = FontWeightNames[EFontWeight.Light];
            }
            else if (weight == EFontWeight.Black || weight == EFontWeight.ExtraBold)
            {
                if (italic)
                    suffix = FontWeightItalicNames[EFontWeight.Bold];
                else
                    suffix = FontWeightNames[EFontWeight.Bold];
            }
            else
            {
                if (italic)
                    suffix = FontWeightItalicNames[EFontWeight.Regular];
                else
                    suffix = FontWeightNames[EFontWeight.Regular];
            }

            if (font.RelatedFonts.TryGetValue(suffix, out foundFont))
                return foundFont;

            return font;
        }
    }
}