using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;

namespace SnapTapCS2
{
    internal static class Theme
    {
        public static bool IsLight { get; private set; }

        public static Brush BgWindow { get; private set; }
        public static Brush BgTitleBar { get; private set; }
        public static Brush BgCard { get; private set; }
        public static Brush BgControl { get; private set; }
        public static Brush BgSubtle { get; private set; }
        public static Brush BorderCard { get; private set; }
        public static Brush BorderControl { get; private set; }

        public static Brush Accent { get; private set; }
        public static Brush AccentContrast { get; private set; }
        public static Brush AccentSoft { get; private set; }

        public static Brush KeyIdleBg { get; private set; }
        public static Brush KeyIdleBorder { get; private set; }
        public static Brush KeyHeldBg { get; private set; }
        public static Brush KeyHeldBorder { get; private set; }
        public static Brush KeyStopBg { get; private set; }

        public static Brush TextPrimary { get; private set; }
        public static Brush TextSecondary { get; private set; }
        public static Brush TextMuted { get; private set; }
        public static Brush StatusError { get; private set; }

        public static readonly FontFamily MainFont = new FontFamily("Segoe UI");
        public static readonly FontFamily MonoFont = new FontFamily("Consolas");

        static Theme()
        {
            Apply(false);
        }

        public static void Apply(bool light)
        {
            IsLight = light;

            if (light)
            {
                BgWindow = CreateBrush(244, 244, 245);
                BgTitleBar = CreateBrush(255, 255, 255);
                BgCard = CreateBrush(255, 255, 255);
                BgControl = CreateBrush(244, 244, 245);
                BgSubtle = CreateBrush(250, 250, 250);
                BorderCard = CreateBrush(228, 228, 231);
                BorderControl = CreateBrush(212, 212, 216);

                Accent = CreateBrush(9, 9, 11);
                AccentContrast = CreateBrush(250, 250, 250);
                AccentSoft = CreateBrush(236, 236, 239);

                KeyIdleBg = CreateBrush(244, 244, 245);
                KeyIdleBorder = CreateBrush(212, 212, 216);
                KeyHeldBg = CreateBrush(228, 228, 231);
                KeyHeldBorder = CreateBrush(113, 113, 122);
                KeyStopBg = CreateBrush(212, 212, 216);

                TextPrimary = CreateBrush(9, 9, 11);
                TextSecondary = CreateBrush(82, 82, 91);
                TextMuted = CreateBrush(113, 113, 122);
                StatusError = CreateBrush(185, 28, 28);
            }
            else
            {
                BgWindow = CreateBrush(9, 9, 11);
                BgTitleBar = CreateBrush(13, 13, 16);
                BgCard = CreateBrush(17, 17, 20);
                BgControl = CreateBrush(24, 24, 27);
                BgSubtle = CreateBrush(13, 13, 16);
                BorderCard = CreateBrush(36, 36, 41);
                BorderControl = CreateBrush(48, 48, 56);

                Accent = CreateBrush(250, 250, 250);
                AccentContrast = CreateBrush(9, 9, 11);
                AccentSoft = CreateBrush(32, 32, 38);

                KeyIdleBg = CreateBrush(24, 24, 27);
                KeyIdleBorder = CreateBrush(48, 48, 56);
                KeyHeldBg = CreateBrush(34, 34, 40);
                KeyHeldBorder = CreateBrush(113, 113, 122);
                KeyStopBg = CreateBrush(42, 42, 50);

                TextPrimary = CreateBrush(250, 250, 250);
                TextSecondary = CreateBrush(161, 161, 170);
                TextMuted = CreateBrush(113, 113, 122);
                StatusError = CreateBrush(220, 38, 38);
            }

            if (Application.Current != null)
            {
                ResourceDictionary res = Application.Current.Resources;
                res["BgWindow"] = BgWindow;
                res["BgTitleBar"] = BgTitleBar;
                res["BgCard"] = BgCard;
                res["BgControl"] = BgControl;
                res["BgSubtle"] = BgSubtle;
                res["BorderCard"] = BorderCard;
                res["BorderControl"] = BorderControl;
                res["Accent"] = Accent;
                res["AccentContrast"] = AccentContrast;
                res["AccentSoft"] = AccentSoft;
                res["TextPrimary"] = TextPrimary;
                res["TextSecondary"] = TextSecondary;
                res["TextMuted"] = TextMuted;
            }
        }

        public static SolidColorBrush CreateBrush(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    internal static class UiFactory
    {
        public static Border CreateCard(string title, string subtitle, out StackPanel body)
        {
            Border card = new Border();
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderCard");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(10);
            card.Padding = new Thickness(14, 11, 14, 11);
            card.Margin = new Thickness(0, 0, 0, 8);

            StackPanel root = new StackPanel();

            if (!string.IsNullOrEmpty(title))
            {
                DockPanel header = new DockPanel();
                header.Margin = new Thickness(0, 0, 0, 7);

                TextBlock titleTb = new TextBlock();
                titleTb.Text = title;
                titleTb.FontFamily = Theme.MainFont;
                titleTb.FontSize = 13.5;
                titleTb.FontWeight = FontWeights.SemiBold;
                titleTb.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                DockPanel.SetDock(titleTb, Dock.Left);
                header.Children.Add(titleTb);

                if (!string.IsNullOrEmpty(subtitle))
                {
                    TextBlock subTb = new TextBlock();
                    subTb.Text = subtitle;
                    subTb.FontFamily = Theme.MainFont;
                    subTb.FontSize = 11;
                    subTb.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                    subTb.HorizontalAlignment = HorizontalAlignment.Right;
                    subTb.VerticalAlignment = VerticalAlignment.Center;
                    header.Children.Add(subTb);
                }

                root.Children.Add(header);
            }

            body = new StackPanel();
            root.Children.Add(body);
            card.Child = root;
            return card;
        }

        public static CheckBox CreateToggleSwitch(bool initial)
        {
            CheckBox cb = new CheckBox();
            cb.IsChecked = initial;
            cb.Cursor = Cursors.Hand;
            cb.VerticalAlignment = VerticalAlignment.Center;

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='CheckBox'>" +
                "  <Border Name='Track' Width='40' Height='22' CornerRadius='11' BorderThickness='1'" +
                "          Background='{DynamicResource BgControl}' BorderBrush='{DynamicResource BorderControl}'>" +
                "    <Border Name='Thumb' Width='16' Height='16' CornerRadius='8' Margin='2,0,2,0'" +
                "            HorizontalAlignment='Left' VerticalAlignment='Center'" +
                "            Background='{DynamicResource TextMuted}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsChecked' Value='True'>" +
                "      <Setter TargetName='Track' Property='Background' Value='{DynamicResource Accent}'/>" +
                "      <Setter TargetName='Track' Property='BorderBrush' Value='{DynamicResource Accent}'/>" +
                "      <Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>" +
                "      <Setter TargetName='Thumb' Property='Background' Value='{DynamicResource AccentContrast}'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";

            cb.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return cb;
        }

        public static Slider CreateStyledSlider(double min, double max, double value, double step)
        {
            Slider slider = new Slider();
            slider.Minimum = min;
            slider.Maximum = max;
            slider.Value = value;
            slider.TickFrequency = step;
            slider.IsSnapToTickEnabled = true;
            slider.IsMoveToPointEnabled = true;
            slider.Cursor = Cursors.Hand;
            slider.Height = 22;
            slider.VerticalAlignment = VerticalAlignment.Center;

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>" +
                "  <Grid VerticalAlignment='Center'>" +
                "    <Border Height='4' CornerRadius='2' Background='{DynamicResource BorderCard}' VerticalAlignment='Center'/>" +
                "    <Track Name='PART_Track'>" +
                "      <Track.DecreaseRepeatButton>" +
                "        <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>" +
                "          <RepeatButton.Template>" +
                "            <ControlTemplate TargetType='RepeatButton'>" +
                "              <Border Height='4' CornerRadius='2' Background='{DynamicResource Accent}'/>" +
                "            </ControlTemplate>" +
                "          </RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.DecreaseRepeatButton>" +
                "      <Track.IncreaseRepeatButton>" +
                "        <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>" +
                "          <RepeatButton.Template>" +
                "            <ControlTemplate TargetType='RepeatButton'>" +
                "              <Border Height='4' Background='Transparent'/>" +
                "            </ControlTemplate>" +
                "          </RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.IncreaseRepeatButton>" +
                "      <Track.Thumb>" +
                "        <Thumb Focusable='False'>" +
                "          <Thumb.Template>" +
                "            <ControlTemplate TargetType='Thumb'>" +
                "              <Border Width='14' Height='14' CornerRadius='7' Background='{DynamicResource AccentContrast}' BorderBrush='{DynamicResource Accent}' BorderThickness='2.5'/>" +
                "            </ControlTemplate>" +
                "          </Thumb.Template>" +
                "        </Thumb>" +
                "      </Track.Thumb>" +
                "    </Track>" +
                "  </Grid>" +
                "</ControlTemplate>";

            slider.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return slider;
        }

        public static Button CreatePillButton(string text, string bgKey, string fgKey, string borderKey, double fontSize, Thickness padding)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.FontFamily = Theme.MainFont;
            btn.FontSize = fontSize;
            btn.FontWeight = FontWeights.SemiBold;
            btn.SetResourceReference(Control.BackgroundProperty, bgKey);
            btn.SetResourceReference(Control.ForegroundProperty, fgKey);
            btn.SetResourceReference(Control.BorderBrushProperty, borderKey);
            btn.BorderThickness = new Thickness(1);
            btn.Padding = padding;
            btn.Cursor = Cursors.Hand;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "Bd");
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "Bd"));
            tpl.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.68, "Bd"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            return btn;
        }

        public static Grid CreateToggleRow(string label, string hint, bool initial, out CheckBox toggle)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 6);

            ColumnDefinition c1 = new ColumnDefinition();
            c1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition c2 = new ColumnDefinition();
            c2.Width = GridLength.Auto;
            row.ColumnDefinitions.Add(c1);
            row.ColumnDefinitions.Add(c2);

            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;
            textCol.Margin = new Thickness(0, 0, 12, 0);

            TextBlock lbl = new TextBlock();
            lbl.Text = label;
            lbl.FontFamily = Theme.MainFont;
            lbl.FontSize = 12.5;
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            textCol.Children.Add(lbl);

            if (!string.IsNullOrEmpty(hint))
            {
                TextBlock h = new TextBlock();
                h.Text = hint;
                h.FontFamily = Theme.MainFont;
                h.FontSize = 11;
                h.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                textCol.Children.Add(h);
            }

            Grid.SetColumn(textCol, 0);
            row.Children.Add(textCol);

            toggle = CreateToggleSwitch(initial);
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);

            return row;
        }

        public static Icon CreateTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                using (GraphicsPath path = CreateRoundedRect(new System.Drawing.Rectangle(1, 1, 30, 30), 7))
                using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(9, 9, 11)))
                using (System.Drawing.Pen border = new System.Drawing.Pen(System.Drawing.Color.FromArgb(250, 250, 250), 1.8f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                using (System.Drawing.Pen arrow = new System.Drawing.Pen(System.Drawing.Color.FromArgb(250, 250, 250), 2.4f))
                {
                    arrow.StartCap = LineCap.Round;
                    arrow.EndCap = LineCap.Round;
                    arrow.LineJoin = LineJoin.Round;
                    g.DrawLines(arrow, new[] {
                        new System.Drawing.Point(11, 10),
                        new System.Drawing.Point(6, 16),
                        new System.Drawing.Point(11, 22)
                    });
                    g.DrawLines(arrow, new[] {
                        new System.Drawing.Point(21, 10),
                        new System.Drawing.Point(26, 16),
                        new System.Drawing.Point(21, 22)
                    });
                }

                using (SolidBrush dot = new SolidBrush(System.Drawing.Color.FromArgb(161, 161, 170)))
                {
                    g.FillEllipse(dot, 13.5f, 13.5f, 5f, 5f);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static ImageSource CreateWindowIconSource()
        {
            using (Icon icon = CreateTrayIcon())
            using (Bitmap bmp = icon.ToBitmap())
            {
                IntPtr hBitmap = bmp.GetHbitmap();
                try
                {
                    BitmapSource src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally
                {
                    NativeMethods.DeleteObject(hBitmap);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(System.Drawing.Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
