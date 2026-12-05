using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RelaUI.DrawHandles;
using RelaUI.Input;
using RelaUI.Text;
using System;
using System.Collections.Generic;
using System.Text;

namespace RelaUI.Components
{
    public class UILabel : UIComponent
    {
        public int Width = 100;
        public int Height = 100;
        public bool AutoHeight = true;

        public bool HasBackground = false;
        public Color BackgroundColor;
        public bool HasBorder = false;
        public Color BorderColor;
        public int BorderWidth;

        private ITextStyler TextStyler = null;
        private List<TextStyles> ComputedStyles = new List<TextStyles>();

        public string Text
        {
            get
            {
                return RenderedText.Text;
            }
            set
            {
                RenderedText.Text = value;
            }
        }
        public RenderedText RenderedText = new RenderedText();
        // if you change Text, or Width, or the font/fontsize, call ProcessText to reprocess it
        // TODO: can we make this reactive somehow?
        public bool TextSplitWords = false; // if this is true, allows words to be hyphenated
        public bool TextOneLineOnly = false;
        public List<string> TextLines = new List<string>();
        // NOTE: to update font, updating above will not auto-update the font
        // you must re-init the label or do SFont = FontManager.ResolveFont(Font, FontSize)
        // TODO: can we fix that somehow?
        public RelaFont SFont;
        public TextSettings FontSettings = new TextSettings();

        public bool Centered = false;
        public bool RightAligned = false; // todo: should probably deprecate these and make this use an EAlignment
        // if true, TextOneLineOnly will add an ellipsis at end if we need to truncate
        public bool TextOneLineEllipsis = false;
        private List<float> LineWidths = new List<float>();

        private TextStyles LayoutStyles = null;
        private List<int> LineStarts = new List<int>();

        public UILabel(float x, float y, int w, int h, string text, string font = "", int? fontsize = null,
            bool autoheight = true)
        {
            this.x = x;
            this.y = y;
            Width = w;
            Height = h;
            Text = text;
            FontSettings.FontName = font;
            FontSettings.FontSize = fontsize != null ? (int)fontsize : 0;

            // need to change these for width/height preferences to be actually used
            AutoHeight = autoheight;
        }

        protected override void SelfInit()
        {
            FontSettings.Color = Style.ForegroundColor;
            BackgroundColor = Style.BackgroundColor;
            BorderColor = Style.BackgroundAccent;
            BorderWidth = Style.BorderWidth;

            SFont = FontSettings.Init(Style);

            ProcessText();
        }

        public void ProcessText()
        {
            if (SFont == null)
                return;

            bool styled = TextStyler != null;
            string raw = null;
            bool truncated = false;

            if (styled)
            {
                // styles must be computed for the whole text before fitting
                raw = RenderedText.Render(SFont);
                TextStyler.PreStyling();
                LayoutStyles = TextStyler.GetTextStyles(SFont, raw, FontSettings, 0, LayoutStyles);
                TextStyler.PostStyling();

                TextHelper.FitToBox(SFont, raw, Width, Height, FontSettings, LayoutStyles, TextLines, TextSplitWords, LineStarts);
            }
            else
            {
                TextHelper.FitToBox(SFont, RenderedText, Width, Height, FontSettings, TextLines, TextSplitWords);
                LineStarts.Clear();
            }

            if (TextOneLineOnly)
            {
                if (TextLines.Count > 1)
                    truncated = true;
                while (TextLines.Count > 1)
                    TextLines.RemoveAt(TextLines.Count - 1);
                while (LineStarts.Count > TextLines.Count)
                    LineStarts.RemoveAt(LineStarts.Count - 1);
            }

            if (AutoHeight)
            {
                Height = TextLines.Count * SFont.LineSpacing; // readjust the height
            }
            while (TextLines.Count * SFont.LineSpacing > Height)
            {
                TextLines.RemoveAt(TextLines.Count - 1);
                if (LineStarts.Count > TextLines.Count)
                    LineStarts.RemoveAt(LineStarts.Count - 1);
            }

            if (styled)
            {
                ComputeStylesFromLayout();

                if (TextOneLineEllipsis && truncated && TextLines.Count == 1 && raw != null)
                {
                    string ellipsisText = TextHelper.TruncateToWidth(SFont, raw, Width, FontSettings, LayoutStyles);
                    if (ellipsisText != raw)
                    {
                        TextLines[0] = ellipsisText;
                        if (LineStarts.Count == 0)
                            LineStarts.Add(0);
                        else
                            LineStarts[0] = 0;
                        ComputeStylesFromLayout();
                    }
                }
            }
            else
            {
                // try to update styling
                ComputeStyles();
            }
        }

        public override int GetWidth()
        {
            return Width;
        }

        public override int GetHeight()
        {
            return Height;
        }

        public int GetTextWidth()
        {
            if (!Initialized)
                throw new Exception("Tried to get Text Width while uninitialized");

            return GetTextWidth(0);
        }
        public int GetTextWidth(int line)
        {
            if (!Initialized)
                throw new Exception("Tried to get Text Width while uninitialized");

            // unsafe justification: comes from renderedText
            if (TextStyler != null && ComputedStyles.Count > 0)
            {
                return TextHelper.GetWidthMultiStylesUnsafe(SFont, TextLines[line], ComputedStyles[line]);
            }
            return TextHelper.GetWidthUnsafe(SFont, TextLines[line], FontSettings);
        }

        protected override void SelfRender(float elapsedms, GraphicsDevice g, SpriteBatch sb, InputManager input, float dx, float dy)
        {
            if (HasBackground)
                Draw.DrawRectangleHandle(sb, (int)dx, (int)dy, Width, Height, BackgroundColor);
            //Draw.DrawRectangleHandle(HandleBackRect, sb, dx, dy, BackgroundColor);
            if (HasBorder)
                Draw.DrawRectangleHandleOutline(sb, (int)dx, (int)dy, Width, Height, BorderColor, BorderWidth);

            for (int i = 0; i < TextLines.Count; i++)
            {
                float cx = 0;
                if (Centered || RightAligned)
                {
                    if (LineWidths.Count <= i)
                    {
                        LineWidths.Add(GetTextWidth(i));
                    }
                    float lineWidth = LineWidths[i];
                    cx = Centered ? (Width - lineWidth) / 2 : Width - lineWidth;
                }

                if (ComputedStyles.Count > i)
                {
                    Draw.DrawTextMultiStyles(g, sb, cx + dx, dy + i * SFont.LineSpacing, 2, SFont.LineSpacing, TextLines[i], ComputedStyles[i]);
                }
                else
                {
                    Draw.DrawText(g, sb, SFont, cx + dx, dy + i * SFont.LineSpacing, TextLines[i], FontSettings);
                }
            }
        }


        public void SetTextStyler(ITextStyler styler)
        {
            TextStyler = styler;
            if (SFont != null)
                ProcessText(); // recompute styles with the new styler
        }

        // the text with any invisible style control characters removed
        public string GetVisibleText(int line)
        {
            if (line < 0 || line >= TextLines.Count)
                return string.Empty;
            if (line >= ComputedStyles.Count || ComputedStyles[line] == null)
                return TextLines[line];
            return TextHelper.GetVisibleText(TextLines[line], ComputedStyles[line]);
        }

        public string GetVisibleText()
        {
            return GetVisibleText(0);
        }

        private void ComputeStylesFromLayout()
        {
            if (SFont == null || LayoutStyles == null)
                return;

            if (ComputedStyles.Count > TextLines.Count)
                ComputedStyles.RemoveRange(TextLines.Count, ComputedStyles.Count - TextLines.Count);
            LineWidths.Clear();

            for (int i = 0; i < TextLines.Count; i++)
            {
                TextStyles existing = i < ComputedStyles.Count && !ReferenceEquals(ComputedStyles[i], DefaultTextStyles)
                    ? ComputedStyles[i]
                    : null;
                int start = i < LineStarts.Count ? LineStarts[i] : 0;
                TextStyles styles = LayoutStyles.Adjust(start, existing);

                if (i < ComputedStyles.Count)
                    ComputedStyles[i] = styles;
                else
                    ComputedStyles.Add(styles);

                if ((Centered || RightAligned) && Initialized)
                    LineWidths.Add(GetTextWidth(i));
            }
        }

        private TextStyles DefaultTextStyles = new TextStyles(new List<TextSettings>() { null }, new List<int>() { 0 }, new List<int>() { 0 }, new List<RelaFont>() { null });
        private void ComputeStyles()
        {
            if (SFont == null)
                return; // not inited
            if (ComputedStyles.Count > TextLines.Count)
                ComputedStyles.RemoveRange(TextLines.Count, ComputedStyles.Count - TextLines.Count);
            LineWidths.Clear();

            if (TextStyler != null)
                TextStyler.PreStyling();
            for (int i = 0; i < TextLines.Count; i++)
            {
                TextStyles styles;
                // if we have no styler, use a default styles set
                if (TextStyler == null || TextLines[i].Length <= 0)
                {
                    DefaultTextStyles.Styles[0] = FontSettings;
                    DefaultTextStyles.Fonts[0] = SFont;
                    styles = DefaultTextStyles;
                }
                else
                {
                    TextStyles existing = i < ComputedStyles.Count && !ReferenceEquals(ComputedStyles[i], DefaultTextStyles)
                        ? ComputedStyles[i]
                        : null;
                    styles = TextStyler.GetTextStyles(SFont, TextLines[i], FontSettings, i, existing);
                }

                if (i < ComputedStyles.Count)
                    ComputedStyles[i] = styles;
                else
                    ComputedStyles.Add(styles);

                if ((Centered || RightAligned) && Initialized)
                    LineWidths.Add(GetTextWidth(i));
            }
            if (TextStyler != null)
                TextStyler.PostStyling();
        }
    }
}
