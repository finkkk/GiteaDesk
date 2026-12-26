using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Drawing = System.Drawing;

namespace GiteaDesk
{
    /// <summary>
    /// 扁平化配色与可复用 WPF 基础控件工厂。
    /// </summary>
    internal static class UiTheme
    {
        // 中性色（Zinc 色阶）与 Gitea 主题绿
        public static readonly Color Surface = Color.FromRgb(255, 255, 255);
        public static readonly Color FooterBg = Color.FromRgb(250, 250, 251);
        public static readonly Color Fill = Color.FromRgb(244, 244, 245);
        public static readonly Color FillSubtle = Color.FromRgb(246, 246, 247);
        public static readonly Color FillHover = Color.FromRgb(233, 233, 236);
        public static readonly Color BorderColor = Color.FromRgb(228, 228, 231);
        public static readonly Color Hairline = Color.FromRgb(239, 239, 242);

        public static readonly Color TextPrimary = Color.FromRgb(24, 24, 27);
        public static readonly Color TextSecondary = Color.FromRgb(82, 82, 91);
        public static readonly Color TextMuted = Color.FromRgb(113, 113, 122);
        public static readonly Color TextFaint = Color.FromRgb(161, 161, 170);

        public static readonly Color Green = Color.FromRgb(86, 151, 37);
        public static readonly Color GreenHover = Color.FromRgb(71, 128, 29);
        public static readonly Color GreenText = Color.FromRgb(63, 115, 24);
        public static readonly Color GreenDot = Color.FromRgb(34, 197, 94);
        public static readonly Color GreenSoft = Color.FromRgb(240, 248, 234);

        public static readonly Color Blue = Color.FromRgb(14, 165, 233);
        public static readonly Color AmberDot = Color.FromRgb(245, 158, 11);
        public static readonly Color AmberSoft = Color.FromRgb(255, 251, 235);
        public static readonly Color AmberText = Color.FromRgb(161, 98, 7);

        public static readonly Color Red = Color.FromRgb(220, 38, 38);
        public static readonly Color RedSoft = Color.FromRgb(254, 242, 242);
        public static readonly Color RedHover = Color.FromRgb(254, 226, 226);

        // 仅保留窗口控制按钮所需的极简矢量路径
        public const string IconMin = "M3.5,8 L12.5,8";
        public const string IconClose = "M4.2,4.2 L11.8,11.8 M11.8,4.2 L4.2,11.8";

        public static SolidColorBrush Brush(Color c)
        {
            return new SolidColorBrush(c);
        }

        public static Border CreateHairline()
        {
            return new Border { Height = 1, Background = Brush(Hairline) };
        }

        public static UIElement CreateVectorPath(string pathData, Color color, double size, double strokeThickness)
        {
            Canvas canvas = new Canvas { Width = 16, Height = 16 };
            canvas.Children.Add(new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = Brush(color),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            return new Viewbox
            {
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
        }

        public static Button CreateFlatButton(string text, Color bg, Color fg, Color hoverBg, double height, double cornerRadius)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                FontSize = 12.5,
                Foreground = Brush(fg),
                Background = Brush(bg),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null, // 移除 WPF 默认黑色虚线焦点框
                Tag = Brush(hoverBg)
            };

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 0, 8, 0));
            bd.AppendChild(cp);
            template.VisualTree = bd;

            // 使用 RelativeSource 绑定 Tag，避免模板密封后动态改色抛异常
            Trigger hoverTrigger = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            Binding hoverBinding = new Binding("Tag")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBinding, "bd"));
            template.Triggers.Add(hoverTrigger);

            Trigger pressedTrigger = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(Border.OpacityProperty, 0.82, "bd"));
            template.Triggers.Add(pressedTrigger);

            btn.Template = template;
            return btn;
        }

        public static void UpdateFlatButton(Button btn, string text, Color bg, Color fg, Color hoverBg)
        {
            btn.Content = text;
            btn.Background = Brush(bg);
            btn.Foreground = Brush(fg);
            btn.Tag = Brush(hoverBg);
        }

        public static Button CreateWindowChromeButton(string iconPathData, Color fg, Color hoverFg, Color hoverBg, string tooltip)
        {
            Button btn = new Button
            {
                Width = 28,
                Height = 28,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                ToolTip = tooltip,
                Content = CreateVectorPath(iconPathData, fg, 11, 1.5)
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger over = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(Border.BackgroundProperty, Brush(hoverBg), "bd"));
            tpl.Triggers.Add(over);

            Trigger down = new Trigger { Property = Button.IsPressedProperty, Value = true };
            down.Setters.Add(new Setter(Border.OpacityProperty, 0.78, "bd"));
            tpl.Triggers.Add(down);

            btn.Template = tpl;
            btn.MouseEnter += delegate { btn.Content = CreateVectorPath(iconPathData, hoverFg, 11, 1.5); };
            btn.MouseLeave += delegate { btn.Content = CreateVectorPath(iconPathData, fg, 11, 1.5); };
            return btn;
        }

        public static Button CreateTextLinkButton(string text, Color fg, Color hoverFg)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 10.5,
                Foreground = Brush(fg),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                VerticalAlignment = VerticalAlignment.Center
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            tpl.VisualTree = cp;
            btn.Template = tpl;
            btn.MouseEnter += delegate { btn.Foreground = Brush(hoverFg); };
            btn.MouseLeave += delegate { btn.Foreground = Brush(fg); };
            return btn;
        }

        public static Grid CreateFlatTextBox(string placeholder, out TextBox textBox)
        {
            Grid wrap = new Grid();
            Border bg = new Border
            {
                Background = Brush(Surface),
                BorderBrush = Brush(BorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Height = 33
            };
            wrap.Children.Add(bg);

            TextBlock ph = new TextBlock
            {
                Text = placeholder,
                FontSize = 11.5,
                Foreground = Brush(TextFaint),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0),
                IsHitTestVisible = false
            };
            wrap.Children.Add(ph);

            TextBox tb = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                Foreground = Brush(TextPrimary),
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(9, 0, 9, 0),
                Height = 33
            };
            tb.TextChanged += delegate
            {
                ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            tb.GotFocus += delegate { bg.BorderBrush = Brush(Green); };
            tb.LostFocus += delegate { bg.BorderBrush = Brush(BorderColor); };
            wrap.Children.Add(tb);

            textBox = tb;
            return wrap;
        }

        public static CheckBox CreateToggleSwitch()
        {
            CheckBox cb = new CheckBox { Cursor = Cursors.Hand, Width = 38, Height = 20, FocusVisualStyle = null };

            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "track");
            track.SetValue(Border.WidthProperty, 38.0);
            track.SetValue(Border.HeightProperty, 20.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            track.SetValue(Border.BackgroundProperty, Brush(BorderColor));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Ellipse), "thumb");
            thumb.SetValue(Ellipse.WidthProperty, 14.0);
            thumb.SetValue(Ellipse.HeightProperty, 14.0);
            thumb.SetValue(Ellipse.FillProperty, Brushes.White);
            thumb.SetValue(Ellipse.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumb.SetValue(Ellipse.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(Ellipse.MarginProperty, new Thickness(3, 0, 0, 0));
            grid.AppendChild(thumb);
            track.AppendChild(grid);
            tpl.VisualTree = track;

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, Brush(Green), "track"));
            checkedTrig.Setters.Add(new Setter(Ellipse.HorizontalAlignmentProperty, HorizontalAlignment.Right, "thumb"));
            checkedTrig.Setters.Add(new Setter(Ellipse.MarginProperty, new Thickness(0, 0, 3, 0), "thumb"));
            tpl.Triggers.Add(checkedTrig);

            cb.Template = tpl;
            return cb;
        }

        public static BitmapSource CreateLogoBitmapSource(int size, TrayIconState state)
        {
            using (Drawing.Bitmap bmp = IconHelper.DrawLogoBitmap(size, state))
            {
                IntPtr hBmp = bmp.GetHbitmap();
                try
                {
                    return Imaging.CreateBitmapSourceFromHBitmap(
                        hBmp, IntPtr.Zero, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                }
                finally
                {
                    DeleteObject(hBmp);
                }
            }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
    }
}
