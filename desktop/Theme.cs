using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ExplosiovaniaModManager
{
    internal static class Theme
    {
        internal static readonly Color Background = Color.FromArgb(16, 19, 25);
        internal static readonly Color Sidebar = Color.FromArgb(22, 26, 34);
        internal static readonly Color Surface = Color.FromArgb(28, 34, 45);
        internal static readonly Color Accent = Color.FromArgb(150, 112, 206);
        internal static readonly Color Amber = Color.FromArgb(244, 175, 102);
        internal static readonly Color Success = Color.FromArgb(114, 201, 160);
        internal static readonly Color Text = Color.FromArgb(240, 242, 246);
        internal static readonly Color Muted = Color.FromArgb(156, 166, 183);
        internal static readonly Color Border = Color.FromArgb(48, 54, 67);
        internal static readonly Color Selected = Color.FromArgb(52, 42, 69);
        internal static readonly Color Hover = Color.FromArgb(44, 50, 64);
        internal static readonly Color Error = Color.FromArgb(255, 169, 169);

        internal static GraphicsPath Round(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ThemedButton : Button
    {
        internal bool Primary;
        internal bool Active;
        internal bool Navigation;
        internal int Radius = 8;
        private bool hover;

        internal ThemedButton()
        {
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 4 || Height < 4) return;
            e.Graphics.Clear(Parent == null ? Theme.Background : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = !Enabled ? Theme.Sidebar : Primary ? (hover ? Color.FromArgb(174, 139, 223) : Theme.Accent) :
                Active ? Theme.Selected : hover ? Theme.Hover : Navigation ? Theme.Sidebar : Theme.Surface;
            using (var path = Theme.Round(new Rectangle(1, 1, Width - 3, Height - 3), Radius))
            using (var brush = new SolidBrush(fill))
            using (var border = new Pen(Focused && ShowFocusCues ? Theme.Accent : Navigation && !Active ? fill : Theme.Border, Focused ? 2 : 1))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(border, path);
            }
            var text = !Enabled ? Theme.Muted : Primary ? Theme.Background : Active ? Color.FromArgb(220, 196, 255) : Theme.Text;
            var alignment = Navigation ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(12, 0, Math.Max(1, Width - 24), Height), text,
                alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class Toggle : CheckBox
    {
        private bool hovering;
        internal Toggle()
        {
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 12 || Height < 12) return;
            e.Graphics.Clear(Parent == null ? Theme.Surface : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var height = Math.Min(Height - 6, Width / 2);
            var bar = new Rectangle(3, (Height - height) / 2, Width - 7, height);
            var dot = height - 6;
            using (var path = Theme.Round(bar, height / 2))
            using (var fill = new SolidBrush(Checked ? Theme.Accent : hovering ? Theme.Hover : Theme.Border))
            using (var rim = new Pen(Focused && ShowFocusCues ? Theme.Text : Theme.Border))
            using (var knob = new SolidBrush(Checked ? Theme.Background : Theme.Muted))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(rim, path);
                e.Graphics.FillEllipse(knob, Checked ? bar.Right - dot - 3 : bar.Left + 3, bar.Top + 3, dot, dot);
            }
        }
    }

    internal sealed class DarkCombo : ComboBox
    {
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if ((message.Msg != 0x000F && message.Msg != 0x0318) || Width < 28 || Height < 10) return;
            using (var graphics = message.Msg == 0x0318 && message.WParam != IntPtr.Zero
                ? Graphics.FromHdc(message.WParam) : CreateGraphics())
            {
                int width = SystemInformation.VerticalScrollBarWidth + 4;
                int x = Width - width / 2 - 2;
                int y = Height / 2;
                using (var fill = new SolidBrush(Theme.Surface))
                using (var border = new Pen(Focused ? Theme.Accent : Theme.Border))
                using (var arrow = new Pen(Theme.Muted, 1.6F))
                {
                    graphics.FillRectangle(fill, Width - width, 1, width - 1, Height - 2);
                    graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.DrawLines(arrow, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
                }
            }
        }
    }

    internal sealed class DarkSlider : Control
    {
        private int value;
        internal int Maximum { get; set; }
        internal decimal Offset { get; set; }
        internal decimal Increment { get; set; }
        internal int Value
        {
            get { return value; }
            set
            {
                var next = Math.Max(0, Math.Min(Maximum, value));
                if (this.value == next) return;
                this.value = next;
                Invalidate();
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        internal event EventHandler ValueChanged;
        private int Inset { get { return Math.Max(8, Height / 3); } }

        internal DarkSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new SliderAccessibility(this); }
        private sealed class SliderAccessibility : ControlAccessibleObject
        {
            private readonly DarkSlider slider;
            internal SliderAccessibility(DarkSlider slider) : base(slider) { this.slider = slider; }
            public override string Value
            {
                get { return (slider.Offset + slider.Value * slider.Increment).ToString(); }
                set
                {
                    decimal number;
                    if (slider.Increment > 0 && Decimal.TryParse(value, out number))
                    {
                        var steps = Math.Round((number - slider.Offset) / slider.Increment);
                        slider.Value = (int)Math.Max(0, Math.Min(slider.Maximum, steps));
                    }
                }
            }
        }

        private void SetFromPointer(int x)
        {
            Value = (int)Math.Round((x - Inset) * (double)Maximum / Math.Max(1, Width - 2 * Inset));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            Capture = true;
            SetFromPointer(e.X);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && (e.Button & MouseButtons.Left) != 0) SetFromPointer(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Capture)
            {
                SetFromPointer(e.X);
                Capture = false;
            }
            base.OnMouseUp(e);
        }
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true;
                default: return base.IsInputKey(keyData);
            }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value--; break;
                case Keys.Right: case Keys.Up: Value++; break;
                case Keys.Home: Value = 0; break;
                case Keys.End: Value = Maximum; break;
                case Keys.PageDown: Value -= Math.Max(1, Maximum / 10); break;
                case Keys.PageUp: Value += Math.Max(1, Maximum / 10); break;
                default: return;
            }
            e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= Inset * 2 || Height < 16) return;
            var graphics = e.Graphics;
            using (var track = new Pen(Theme.Border, 4F))
            using (var progress = new Pen(Theme.Accent, 4F))
            using (var thumb = new SolidBrush(Theme.Accent))
            using (var focus = new Pen(Theme.Text))
            {
                var start = Inset;
                var end = Width - Inset;
                var position = start + (end - start) * Value / Math.Max(1, Maximum);
                var y = Height / 2;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawLine(track, start, y, end, y);
                graphics.DrawLine(progress, start, y, position, y);
                graphics.FillEllipse(thumb, position - 6, y - 6, 12, 12);
                if (Focused) graphics.DrawEllipse(focus, position - 8, y - 8, 16, 16);
            }
        }
    }

    internal sealed class Card : Panel
    {
        internal int Radius = 12;
        internal Card()
        {
            BackColor = Theme.Surface;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Theme.Background : Parent.BackColor);
            if (Width < 4 || Height < 4) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            using (var fill = new SolidBrush(BackColor))
            using (var pen = new Pen(Theme.Border))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class FallbackMark : Control
    {
        internal string Category;
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 4 || Height < 4) return;
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var color = String.Equals(Category, "Movement", StringComparison.OrdinalIgnoreCase) ? Theme.Accent :
                String.Equals(Category, "Visual", StringComparison.OrdinalIgnoreCase) ? Theme.Amber : Theme.Success;
            var x = Width / 2f;
            var y = Height / 2f;
            var size = Math.Min(Width, Height);
            using (var plate = new SolidBrush(Theme.Selected))
            using (var pen = new Pen(color, Math.Max(1.5f, size / 22f)))
            using (var path = Theme.Round(new Rectangle(1, 1, Width - 3, Height - 3), Math.Max(5, Width / 5)))
            {
                e.Graphics.FillPath(plate, path);
                if (Color.Equals(color, Theme.Accent))
                {
                    var r = size * .255f;
                    e.Graphics.DrawArc(pen, x - r, y - r, 2 * r, 2 * r, 135, 270);
                    e.Graphics.DrawLine(pen, x, y + size * .07f, x + size * .13f, y - size * .12f);
                }
                else
                {
                    var r = size * .23f;
                    e.Graphics.DrawPolygon(pen, new[] { new PointF(x, y-r), new PointF(x+r,y), new PointF(x,y+r), new PointF(x-r,y) });
                    e.Graphics.DrawLine(pen, x, y-r*.5f, x, y+r*.5f);
                    e.Graphics.DrawLine(pen, x-r*.5f, y, x+r*.5f, y);
                }
            }
        }
    }
}
