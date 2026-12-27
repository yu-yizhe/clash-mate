using System.Drawing;

internal sealed class WindowPalette
{
    public static readonly WindowPalette Dark = new WindowPalette(true, "#20232A", "#292D35", "#313741", "#3C4450",
        "#F1F4F8", "#B7C0CC", "#263939", "#2F4744", "#92DAC6", "#92DAC6", "#132823", "#A8E8D6", "#78C2AE",
        "#626A75", "#8B949E");

    public static readonly WindowPalette Light = new WindowPalette(false, "#F7F6F4", "#FFFFFF", "#F4F3F1", "#E5E2DD",
        "#272624", "#625F59", "#F1F0ED", "#EEECE8", "#56514A", "#F5C9A6", "#472F21", "#F7D3B6", "#EFB98D",
        "#B3B0AC", "#817E7A");

    public readonly bool IsDark;
    public readonly Color Canvas, Card, ControlFill, Stroke, Ink, Muted, Soft, Selected;
    public readonly Color Accent, AccentFill, AccentInk, AccentHover, AccentPressed;
    public readonly Color InputBorder, InputFocusBorder;

    private WindowPalette(bool isDark, string canvas, string card, string controlFill, string stroke,
        string ink, string muted, string soft, string selected, string accent, string accentFill,
        string accentInk, string accentHover, string accentPressed, string inputBorder, string inputFocusBorder)
    {
        IsDark = isDark;
        Canvas = ColorTranslator.FromHtml(canvas);
        Card = ColorTranslator.FromHtml(card);
        ControlFill = ColorTranslator.FromHtml(controlFill);
        Stroke = ColorTranslator.FromHtml(stroke);
        Ink = ColorTranslator.FromHtml(ink);
        Muted = ColorTranslator.FromHtml(muted);
        Soft = ColorTranslator.FromHtml(soft);
        Selected = ColorTranslator.FromHtml(selected);
        Accent = ColorTranslator.FromHtml(accent);
        AccentFill = ColorTranslator.FromHtml(accentFill);
        AccentInk = ColorTranslator.FromHtml(accentInk);
        AccentHover = ColorTranslator.FromHtml(accentHover);
        AccentPressed = ColorTranslator.FromHtml(accentPressed);
        InputBorder = ColorTranslator.FromHtml(inputBorder);
        InputFocusBorder = ColorTranslator.FromHtml(inputFocusBorder);
    }
}
