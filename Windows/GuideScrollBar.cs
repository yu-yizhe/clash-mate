using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class GuideScrollBar : Control
{
    private const int Inset = 5;
    private const int MinimumThumb = 24;
    private const int LineStep = 24;
    private readonly Panel viewport;
    private readonly Panel clip;
    private WindowPalette palette = WindowPalette.Dark;
    private int dragOffset;
    private int wheelRemainder;
    private bool dragging;
    private bool hovered;

    public GuideScrollBar(Panel viewport, Panel clip)
    {
        this.viewport = viewport;
        this.clip = clip;
        AccessibleName = "说明书滚动条";
        AccessibleRole = AccessibleRole.ScrollBar;
        TabStop = false;
        Visible = false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        viewport.Layout += delegate { Sync(); };
        viewport.ClientSizeChanged += delegate { Sync(); };
        viewport.Scroll += delegate { Invalidate(); };
        viewport.MouseWheel += delegate { Invalidate(); };
    }

    public void Sync()
    {
        int width = Math.Max(0, viewport.Width - viewport.ClientSize.Width);
        bool show = viewport.VerticalScroll.Visible && width > 0;
        clip.Width = show ? viewport.Width - width : viewport.Width;
        Bounds = new Rectangle(viewport.Right - width, viewport.Top, width, viewport.Height);
        Visible = show;
        Invalidate();
    }

    public void SetPalette(WindowPalette colors)
    {
        palette = colors;
        BackColor = colors.Canvas;
        Invalidate();
    }

    private int Position { get { return -viewport.AutoScrollPosition.Y; } }
    private int PageSize { get { return viewport.VerticalScroll.LargeChange; } }
    private int Limit { get { return Math.Max(0, viewport.VerticalScroll.Maximum - PageSize + 1); } }
    private int TrackHeight { get { return Math.Max(0, Height - 2 * Inset); } }

    private Rectangle Thumb()
    {
        int track = TrackHeight;
        int width = Math.Min(8, Width);
        int total = PageSize + Limit;
        if (track == 0 || width == 0 || total == 0) return Rectangle.Empty;
        int height = Math.Min(track, Math.Max(MinimumThumb, (int)Math.Round(track * (double)PageSize / total)));
        int offset = Limit == 0 ? 0 : (int)Math.Round((track - height) * (double)Position / Limit);
        return new Rectangle((Width - width) / 2, Inset + offset, width, height);
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        Rectangle thumb = Thumb();
        if (thumb.IsEmpty) return;
        float diameter = Math.Min(thumb.Width, thumb.Height);
        using (var path = new GraphicsPath())
        using (var brush = new SolidBrush(hovered || dragging ? palette.InputFocusBorder : palette.InputBorder))
        {
            path.AddArc(thumb.Left, thumb.Top, diameter, diameter, 180, 180);
            path.AddArc(thumb.Left, thumb.Bottom - diameter, diameter, diameter, 0, 180);
            path.CloseFigure();
            args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            args.Graphics.FillPath(brush, path);
        }
    }

    protected override void OnMouseDown(MouseEventArgs args)
    {
        base.OnMouseDown(args);
        if (args.Button != MouseButtons.Left) return;
        Rectangle thumb = Thumb();
        if (args.Y >= thumb.Top && args.Y < thumb.Bottom)
        {
            dragging = true;
            dragOffset = args.Y - thumb.Top;
            Capture = true;
            Invalidate();
        }
        else ScrollTo(Position + (args.Y < thumb.Top ? -PageSize : PageSize));
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (!dragging || !Capture) return;
        int travel = TrackHeight - Thumb().Height;
        if (travel > 0) ScrollTo((int)Math.Round((args.Y - Inset - dragOffset) * (double)Limit / travel));
    }

    protected override void OnMouseCaptureChanged(EventArgs args)
    {
        base.OnMouseCaptureChanged(args);
        if (!Capture) dragging = false;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs args)
    {
        base.OnMouseEnter(args);
        hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs args)
    {
        base.OnMouseLeave(args);
        hovered = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs args)
    {
        const int wheelDelta = 120;
        wheelRemainder += args.Delta;
        int steps = wheelRemainder / wheelDelta;
        wheelRemainder %= wheelDelta;
        int lines = SystemInformation.MouseWheelScrollLines;
        ScrollTo(Position - steps * (lines < 0 ? PageSize : lines * LineStep));
        var handled = args as HandledMouseEventArgs;
        if (handled != null) handled.Handled = true;
        base.OnMouseWheel(args);
    }

    public void ScrollWithKey(object sender, KeyEventArgs args)
    {
        if (!Visible || args.Modifiers != Keys.None) return;
        switch (args.KeyCode)
        {
            case Keys.Up: ScrollTo(Position - LineStep); break;
            case Keys.Down: ScrollTo(Position + LineStep); break;
            case Keys.PageUp: ScrollTo(Position - PageSize); break;
            case Keys.PageDown: ScrollTo(Position + PageSize); break;
            case Keys.Home: ScrollTo(0); break;
            case Keys.End: ScrollTo(Limit); break;
            default: return;
        }
        args.SuppressKeyPress = true;
    }

    private void ScrollTo(int value)
    {
        viewport.AutoScrollPosition = new Point(-viewport.AutoScrollPosition.X, Math.Min(Limit, Math.Max(0, value)));
        Invalidate();
    }
}
