using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SkySuiteLauncher;

/// <summary>A rounded, owner-painted Button retaining native sizing and input behavior.</summary>
internal class RoundedButton : Button
{
    bool hovered, mousePressed, keyPressed;

    public RoundedButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor | ControlStyles.Opaque, true);
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        UseCompatibleTextRendering = false;
        TextAlign = ContentAlignment.MiddleCenter;
    }

    protected bool IsHovered => hovered;
    protected bool IsPressed => keyPressed || mousePressed && hovered;

    protected virtual Color SurfaceColor
    {
        get
        {
            if (!Enabled || !IsHovered && !IsPressed) return BackColor;
            if (BackColor.A == 0) return Color.FromArgb(IsPressed ? 42 : 22, ForeColor);
            var contrast = BackColor.GetBrightness() < 0.5f ? Color.White : Color.Black;
            return Blend(BackColor, contrast, IsPressed ? 0.12f : 0.06f);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        PaintSurfaceBackground(e.Graphics);
    }

    void PaintSurfaceBackground(Graphics graphics)
    {
        // All launcher surfaces use solid colors. Replaying parent painting in a
        // translated child buffer can pull native text into the button and leave
        // its corners uninitialized during real WM_PAINT (unlike DrawToBitmap).
        Color color = SystemColors.Control;
        for (Control? surface = Parent; surface != null; surface = surface.Parent)
            if (surface.BackColor.A == 255) { color = surface.BackColor; break; }
        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        // Opaque controls own the complete paint pass, including idle reset icons
        // and the pixels outside the rounded fill. Never reuse stale buffer pixels.
        PaintSurfaceBackground(e.Graphics);
        var state = e.Graphics.Save();
        try
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            float border = FlatAppearance.BorderSize * scale;
            float inset = Math.Max(0.75f * scale, border / 2f);
            var surface = new RectangleF(inset, inset, Math.Max(0, Width - 2 * inset), Math.Max(0, Height - 2 * inset));
            if (surface.Width <= 0 || surface.Height <= 0) return;
            using var rounded = RoundedRectangle(surface, 5.5f * scale);
            var fill = SurfaceColor;
            if (fill.A > 0)
            {
                using var brush = new SolidBrush(fill);
                e.Graphics.FillPath(brush, rounded);
            }
            if (border > 0)
            {
                var color = FlatAppearance.BorderColor.IsEmpty ? ForeColor : FlatAppearance.BorderColor;
                using var outline = new Pen(color, border) { LineJoin = LineJoin.Round };
                e.Graphics.DrawPath(outline, rounded);
            }
            PaintButtonContent(e.Graphics, scale);
            if (Enabled && Focused && ShowFocusCues)
            {
                using var focus = new Pen(Color.FromArgb(180, ForeColor), Math.Max(1, scale)) { DashStyle = DashStyle.Dot };
                e.Graphics.DrawPath(focus, rounded);
            }
        }
        finally { e.Graphics.Restore(state); }
    }

    protected virtual void PaintButtonContent(Graphics graphics, float scale)
    {
        if (string.IsNullOrEmpty(Text)) return;
        int border = (int)MathF.Ceiling(FlatAppearance.BorderSize * scale);
        var content = Rectangle.FromLTRB(Padding.Left + border, Padding.Top + border,
            ClientSize.Width - Padding.Right - border, ClientSize.Height - Padding.Bottom - border);
        if (content.Width <= 0 || content.Height <= 0) return;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
        if (!UseMnemonic) flags |= TextFormatFlags.NoPrefix;
        else if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(graphics, Text, Font, content, ForeColor, flags);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { mousePressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left) { mousePressed = false; Invalidate(); } }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) { mousePressed = false; Invalidate(); } }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (Enabled && Focused && (e.KeyCode is Keys.Space or Keys.Enter)) { keyPressed = true; Invalidate(); } }
    protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode is Keys.Space or Keys.Enter) { keyPressed = false; Invalidate(); } }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); keyPressed = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); if (!Enabled) hovered = mousePressed = keyPressed = false; Invalidate(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Invalidate(); }

    protected static Color Blend(Color background, Color foreground, float amount) => Color.FromArgb(255,
        (int)MathF.Round(background.R + (foreground.R - background.R) * amount),
        (int)MathF.Round(background.G + (foreground.G - background.G) * amount),
        (int)MathF.Round(background.B + (foreground.B - background.B) * amount));

    static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure(); return path;
    }
}
