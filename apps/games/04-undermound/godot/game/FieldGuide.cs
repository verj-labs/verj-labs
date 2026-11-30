using Godot;

namespace Undermound.Game;

/// <summary>
/// The field-guide look of the interface: paper panels, ink text, a rust accent, IM Fell English
/// for headings (like an old natural-history plate), Instrument Sans for reading and Caveat for the
/// handwritten field notes. Fonts are SIL Open Font License; their licences are in godot/fonts.
/// </summary>
public static class FieldGuide
{
    public static readonly Color Paper = new(0.945f, 0.918f, 0.851f, 0.95f);
    public static readonly Color PaperSolid = new(0.945f, 0.918f, 0.851f);
    public static readonly Color PaperDark = new(0.875f, 0.835f, 0.745f);
    public static readonly Color PaperDeep = new(0.80f, 0.75f, 0.64f);
    public static readonly Color Ink = new(0.17f, 0.13f, 0.09f);
    public static readonly Color InkFaded = new(0.42f, 0.35f, 0.27f);
    public static readonly Color Rust = new(0.62f, 0.29f, 0.10f);
    public static readonly Color Leaf = new(0.30f, 0.43f, 0.18f);
    public static readonly Color Blood = new(0.66f, 0.16f, 0.12f);
    public static readonly Color Rule = new(0.55f, 0.45f, 0.33f);

    private static Font? _heading, _headingItalic, _body, _bodyBold, _hand;

    public static Font Heading => _heading ??= Load("IMFellEnglish-Regular.woff2");
    public static Font HeadingItalic => _headingItalic ??= Load("IMFellEnglish-Italic.woff2");
    public static Font Body => _body ??= Load("InstrumentSans-Regular.woff2");
    public static Font BodyBold => _bodyBold ??= Load("InstrumentSans-SemiBold.woff2");
    public static Font Hand => _hand ??= Load("Caveat-Medium.woff2");

    /// <summary>Load a bundled font, with Godot's own font behind it for any missing symbol.</summary>
    private static Font Load(string file)
    {
        Font? f = ResourceLoader.Exists($"res://fonts/{file}") ? GD.Load<Font>($"res://fonts/{file}") : null;
        if (f == null)
        {
            var dyn = new FontFile();
            if (dyn.LoadDynamicFont(ProjectSettings.GlobalizePath($"res://fonts/{file}")) == Error.Ok) f = dyn;
        }
        if (f == null) return ThemeDB.FallbackFont;
        f.Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont };
        return f;
    }

    public static StyleBoxFlat Box(Color bg, int radius = 6, int border = 1, Color? borderColour = null)
    {
        var s = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = borderColour ?? Rule,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            ShadowColor = new Color(0.1f, 0.06f, 0.02f, 0.28f),
            ShadowSize = 6,
            ShadowOffset = new Vector2(0, 3),
        };
        s.BorderWidthTop = s.BorderWidthBottom = s.BorderWidthLeft = s.BorderWidthRight = border;
        return s;
    }

    /// <summary>The theme every HUD control inherits: body font and ink on paper.</summary>
    public static Theme Theme()
    {
        var t = new Theme { DefaultFont = Body, DefaultFontSize = 16 };
        t.SetColor("font_color", "Label", Ink);
        t.SetColor("font_color", "CheckButton", Ink);
        t.SetColor("font_hover_color", "CheckButton", Rust);
        t.SetColor("font_pressed_color", "CheckButton", Ink);
        t.SetColor("default_color", "RichTextLabel", Ink);
        var sep = new StyleBoxLine { Color = new Color(Rule, 0.6f), Thickness = 1 };
        t.SetStylebox("separator", "HSeparator", sep);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = new Color(Rule, 0.6f), Thickness = 1, Vertical = true });
        var grabber = new StyleBoxFlat { BgColor = PaperDeep, ContentMarginTop = 3, ContentMarginBottom = 3 };
        grabber.CornerRadiusTopLeft = grabber.CornerRadiusTopRight = grabber.CornerRadiusBottomLeft = grabber.CornerRadiusBottomRight = 3;
        t.SetStylebox("slider", "HSlider", grabber);
        var fill = (StyleBoxFlat)grabber.Duplicate();
        fill.BgColor = Rust;
        t.SetStylebox("grabber_area", "HSlider", fill);
        t.SetStylebox("grabber_area_highlight", "HSlider", fill);
        return t;
    }
}
