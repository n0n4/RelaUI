using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RelaUI.Input;
using RelaUI.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RelaUI.Components
{
    // todo: I kind of ended up adding the textstyler functionality to the default label-- should we deprecate this one?
    public class UIRichLabel : UIComponent
    {

        public int Width = 100;
        public int Height = 100;
        public bool AutoHeight = true;

        public bool HasBackground = false;
        public Color BackgroundColor;
        public bool HasBorder = false;
        public Color BorderColor;
        public int BorderWidth;


        public string Text
        {
            get
            {
                return RenderedText.Text;
            }
            set
            {
                if (value != RenderedText.Text)
                {
                    RenderedText.Text = value;
                    if (SFont != null)
                        ProcessText();
                    else
                        ComputeStyles();
                }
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

        private ITextStyler TextStyler = null;
        private List<TextStyles> ComputedStyles = new List<TextStyles>();
        private TextStyles LayoutStyles = null;
        private List<int> LineStarts = new List<int>();

        public UIRichLabel(float x, float y, int w, int h, string text, ITextStyler styler,
            string font = "", int? fontsize = null, bool autoheight = true)
        {
            this.x = x;
            this.y = y;
            Width = w;
            Height = h;
            Text = text;
            FontSettings.FontName = font;
            FontSettings.FontSize = fontsize != null ? (int)fontsize : 0;
            TextStyler = styler;

            // need to change these for width/height preferences to be actually used
            AutoHeight = autoheight;

            ComputeStyles();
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
            if (styled)
            {
                string raw = RenderedText.Render(SFont);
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
                ComputeStylesFromLayout();
            else
                ComputeStyles();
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

            if (TextLines.Count == 0)
                return 0;

            // unsafe justification: comes from renderedText
            if (ComputedStyles.Count > 0 && ComputedStyles[0] != null)
                return TextHelper.GetWidthMultiStylesUnsafe(SFont, TextLines[0], ComputedStyles[0]);
            return TextHelper.GetWidthUnsafe(SFont, TextLines[0], FontSettings);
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
                Draw.DrawTextMultiStyles(g, sb, dx, dy + i * SFont.LineSpacing, dx, dy, TextLines[i], ComputedStyles[i]);
            }
        }

        public void SetTextStyler(ITextStyler styler)
        {
            TextStyler = styler;
            if (SFont != null)
                ProcessText(); // recompute styles with the new styler
        }

        private void ComputeStylesFromLayout()
        {
            if (SFont == null || LayoutStyles == null)
                return;

            if (ComputedStyles.Count > TextLines.Count)
                ComputedStyles.RemoveRange(TextLines.Count, ComputedStyles.Count - TextLines.Count);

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
            }
        }

        private TextStyles DefaultTextStyles = new TextStyles(new List<TextSettings>() { null }, new List<int>() { 0 }, new List<int>() { 0 }, new List<RelaFont>() { null });
        private void ComputeStyles()
        {
            if (SFont == null)
                return; // not inited

            if (ComputedStyles.Count > TextLines.Count)
                ComputedStyles.RemoveRange(TextLines.Count, ComputedStyles.Count - TextLines.Count);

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
            }
            if (TextStyler != null)
                TextStyler.PostStyling();
        }
    }
}
