using System.Drawing;
using System.Windows.Forms;

namespace SkySuiteLauncher;

/// <summary>Checks rendered content against its actual allocation, independent of layout row sizes.</summary>
internal static class LayoutChecks
{
    internal static void Verify(MainForm form)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.InvokeRequired) throw new InvalidOperationException("Run layout checks on the form's UI thread.");
        if (!form.Visible) throw new InvalidOperationException("Show the probe form before checking its visible layout.");
        form.CreateControl();
        // Inspect the settled application layout. Forcing recursive layout here
        // can repair a production reflow bug before the assertions observe it.
        form.Update();
        var failures = new List<string>();
        foreach (var control in Descendants(form).Where(control => control.Visible))
        {
            int tolerance = Math.Max(1, (int)Math.Ceiling(control.DeviceDpi / 96d));
            CheckBounds(control, tolerance, failures);
            switch (control)
            {
                case Button button when !string.IsNullOrWhiteSpace(button.Text):
                    CheckButton(button, tolerance, failures);
                    break;
                case Label label when !string.IsNullOrWhiteSpace(label.Text):
                    CheckLabel(label, tolerance, failures);
                    break;
                case CheckBox or RadioButton:
                    var preferred = control.GetPreferredSize(Size.Empty);
                    if (preferred.Width > control.ClientSize.Width + tolerance || preferred.Height > control.ClientSize.Height + tolerance)
                        Fail(failures, control, $"caption needs {preferred.Width}x{preferred.Height}, allocated {control.ClientSize.Width}x{control.ClientSize.Height}");
                    break;
                case GroupBox group when !string.IsNullOrWhiteSpace(group.Text):
                    var caption = TextRenderer.MeasureText(group.Text, group.Font, Size.Empty, TextFormatFlags.SingleLine);
                    if (caption.Width > group.ClientSize.Width - group.Padding.Horizontal + tolerance || caption.Height > group.ClientSize.Height + tolerance)
                        Fail(failures, group, "group caption does not fit");
                    break;
            }
        }
        if (failures.Count != 0)
            throw new InvalidOperationException("Layout check failed:\n" + string.Join("\n", failures.Distinct().Take(20)));
    }

    static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            // Numeric/text/combo internals are native implementation details, not application layout.
            if (IsNativeField(child)) continue;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    static bool IsNativeField(Control control) => control is UpDownBase or ComboBox or TextBoxBase or DateTimePicker;

    static Rectangle Content(Control control, int border = 0)
    {
        var content = control.ClientRectangle;
        content.X += control.Padding.Left + border;
        content.Y += control.Padding.Top + border;
        content.Width = Math.Max(0, content.Width - control.Padding.Horizontal - border * 2);
        content.Height = Math.Max(0, content.Height - control.Padding.Vertical - border * 2);
        return content;
    }

    static void CheckLabel(Label label, int tolerance, List<string> failures)
    {
        int border = label.BorderStyle == BorderStyle.None ? 0 : label.BorderStyle == BorderStyle.FixedSingle ? 1 : 2;
        var content = Content(label, border);
        var flags = label.AutoEllipsis ? TextFormatFlags.SingleLine : TextFormatFlags.WordBreak;
        if (!label.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
        var required = TextRenderer.MeasureText(label.Text, label.Font,
            new Size(Math.Max(1, content.Width), int.MaxValue), flags);
        // Ellipsis is intentional for the executable path; its line must still fit vertically.
        if (required.Height > content.Height + tolerance || !label.AutoEllipsis && required.Width > content.Width + tolerance)
            Fail(failures, label, $"text needs {required.Width}x{required.Height}, content is {content.Width}x{content.Height}");
        if (label.AutoSize && label.MaximumSize.Width == 0 && !label.AutoEllipsis)
        {
            var preferred = label.GetPreferredSize(Size.Empty);
            if (preferred.Height > label.Height + tolerance)
                Fail(failures, label, $"preferred text height {preferred.Height} exceeds allocated height {label.Height}");
        }
    }

    static void CheckButton(Button button, int tolerance, List<string> failures)
    {
        int border = button.FlatStyle is FlatStyle.Flat or FlatStyle.Popup ? button.FlatAppearance.BorderSize : 2;
        var content = Content(button, border);
        var flags = button.Text.Contains('\n') ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine;
        if (!button.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
        var required = TextRenderer.MeasureText(button.Text, button.Font,
            new Size(Math.Max(1, content.Width), int.MaxValue), flags);
        if (required.Width > content.Width + tolerance || required.Height > content.Height + tolerance)
            Fail(failures, button, $"button text needs {required.Width}x{required.Height}, content is {content.Width}x{content.Height}");
        if (button.TextAlign != ContentAlignment.MiddleCenter)
            Fail(failures, button, "button text is not centered");
        if (button.Image == null && (Math.Abs(button.Padding.Left - button.Padding.Right) > tolerance || Math.Abs(button.Padding.Top - button.Padding.Bottom) > tolerance))
            Fail(failures, button, "asymmetric padding shifts the centered button text");

        // A path label and its adjacent action should share a vertical center, regardless of row height.
        if (button.Parent is TableLayoutPanel table)
        {
            int row = table.GetRow(button);
            foreach (var path in table.Controls.OfType<Label>().Where(label => label.Visible && label.AutoEllipsis && table.GetRow(label) == row))
                if (Math.Abs((button.Top + button.Height / 2d) - (path.Top + path.Height / 2d)) > tolerance)
                    Fail(failures, button, "action and adjacent path label have different vertical centers");
        }
    }

    static void CheckBounds(Control control, int tolerance, List<string> failures)
    {
        if (control.Parent == null) return;
        var parent = control.Parent;
        var available = parent is GroupBox ? parent.DisplayRectangle : parent.ClientRectangle;
        var bounds = control.Bounds;
        bool verticalScroll = parent is ScrollableControl scroll && scroll.AutoScroll;
        if (bounds.Left < available.Left - tolerance || bounds.Right > available.Right + tolerance ||
            !verticalScroll && (bounds.Top < available.Top - tolerance || bounds.Bottom > available.Bottom + tolerance))
            Fail(failures, control, $"bounds {bounds} exceed parent content {available}");

        if (parent is not TableLayoutPanel table || table.AutoScroll || table.CellBorderStyle != TableLayoutPanelCellBorderStyle.None || table.RightToLeft == RightToLeft.Yes) return;
        var cell = table.GetCellPosition(control);
        var columns = table.GetColumnWidths();
        var rows = table.GetRowHeights();
        if (cell.Column < 0 || cell.Row < 0 || cell.Column >= columns.Length || cell.Row >= rows.Length) return;
        int width = columns.Skip(cell.Column).Take(table.GetColumnSpan(control)).Sum();
        int height = rows.Skip(cell.Row).Take(table.GetRowSpan(control)).Sum();
        var allocation = new Rectangle(table.Padding.Left + columns.Take(cell.Column).Sum(), table.Padding.Top + rows.Take(cell.Row).Sum(), width, height);
        if (bounds.Left < allocation.Left - tolerance || bounds.Right > allocation.Right + tolerance || bounds.Top < allocation.Top - tolerance || bounds.Bottom > allocation.Bottom + tolerance)
            Fail(failures, control, $"bounds {bounds} exceed table cell {allocation}");
    }

    static void Fail(List<string> failures, Control control, string problem)
    {
        string text = control.Text.Replace('\r', ' ').Replace('\n', ' ');
        if (text.Length > 90) text = text[..87] + "...";
        failures.Add($"{control.GetType().Name} '{text}' ({(control.Enabled ? "enabled" : "disabled")}): {problem}");
    }
}
