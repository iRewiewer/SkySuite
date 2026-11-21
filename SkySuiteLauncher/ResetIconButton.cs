using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SkySuiteLauncher;

/// <summary>
/// A compact reset action. ForeColor colors the vector icon; an opaque BackColor
/// supplies the hover fill. Idle is transparent. Set AccessibleName and a ToolTip
/// at the call site; Text is not rendered and Font does not affect icon sizing.
/// </summary>
internal sealed class ResetIconButton : RoundedButton
{
    public ResetIconButton()
    {
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent; Padding = Padding.Empty; Text = string.Empty;
        TabStop = true; AccessibleRole = AccessibleRole.PushButton; Cursor = Cursors.Hand;
    }

    protected override Size DefaultSize => new(24, 24);

    public override Size GetPreferredSize(Size proposedSize)
    {
        int side = LogicalToDeviceUnits(24);
        return new Size(Math.Max(side, MinimumSize.Width), Math.Max(side, MinimumSize.Height));
    }

    protected override Color SurfaceColor => !Enabled || !IsHovered && !IsPressed ? Color.Transparent
        : BackColor.A == 0 ? Color.FromArgb(IsPressed ? 42 : 22, ForeColor)
        : IsPressed ? Blend(BackColor, ForeColor, 0.13f) : BackColor;

    protected override void PaintButtonContent(Graphics graphics, float scale)
    {
        Color iconColor = Enabled ? ForeColor : Blend(Parent?.ForeColor ?? SystemColors.ControlText,
            Parent?.BackColor ?? SystemColors.Control, 0.62f);
        using var icon = new GraphicsPath();
        icon.AddArc(-6, -6, 12, 12, -140, -310);
        icon.StartFigure();
        icon.AddLines(new[] { new PointF(3, -8.1f), new PointF(0, -6), new PointF(3, -3.9f) });
        var bounds = icon.GetBounds();
        using var transform = new Matrix(scale, 0, 0, scale,
            ClientSize.Width / 2f - (bounds.Left + bounds.Width / 2f) * scale,
            ClientSize.Height / 2f - (bounds.Top + bounds.Height / 2f) * scale);
        icon.Transform(transform);
        using var pen = new Pen(iconColor, 1.4f * scale)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        graphics.DrawPath(pen, icon);
    }
}