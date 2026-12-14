using System;
using System.Windows;
using System.Windows.Media;

namespace BBPlusLauncher.Core
{
    /// <summary>
    /// 全局主题引擎。
    /// 逐行移植自 PCL 的 ModSecret.vb（ThemeRefresh / ThemeRefreshMain）：
    /// 由色相、饱和度、亮度微调推导 8 级颜色阶梯，同时提供顶栏三段渐变与彩色背景。
    /// </summary>
    public static class Theme
    {
        // ===== 主题参数（对应 PCL 的 UiLauncherHue / Sat / Delta / Light） =====
        public static int Hue = 218;
        public static int Sat = 96;
        /// <summary>亮度微调，-20 ~ 20，0 为默认。</summary>
        public static int Light = 0;
        /// <summary>顶栏色相差，0 为纯色，正负各偏一个色相。</summary>
        public static int Delta = 0;
        /// <summary>UiBackgroundColorful：叠加彩色背景。</summary>
        public static bool Colorful = true;
        /// <summary>UiLauncherTransparent：0~1000，实际窗口不透明度 = 0.4 + v/1000。</summary>
        public static int Transparent = 600;

        // ===== 颜色阶梯 =====
        public static Color Color1 { get; private set; }
        public static Color Color2 { get; private set; }
        public static Color Color3 { get; private set; }
        public static Color Color4 { get; private set; }
        public static Color Color5 { get; private set; }
        public static Color Color6 { get; private set; }
        public static Color Color7 { get; private set; }
        public static Color Color8 { get; private set; }
        public static Color ColorBg0 { get; private set; }
        public static Color ColorBg1 { get; private set; }

        public static readonly Color Gray4 = Color.FromRgb(166, 166, 166);

        /// <summary>主题刷新完成（标题栏、背景需要重新绘制）。</summary>
        public static event Action Changed;

        // ===== HSL → RGB（PCL 的 MyColor.FromHSL2，S/L 以百分比表示） =====
        public static Color FromHsl(double hue, double sat, double light)
        {
            hue = ((hue % 360) + 360) % 360;
            double s = Math.Max(0, Math.Min(100, sat)) / 100.0;
            double l = Math.Max(0, Math.Min(100, light)) / 100.0;

            if (s == 0)
            {
                byte g = (byte)Math.Round(l * 255);
                return Color.FromRgb(g, g, g);
            }

            double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            double p = 2 * l - q;
            return Color.FromRgb(
                (byte)Math.Round(HueToRgb(p, q, hue / 360.0 + 1.0 / 3.0) * 255),
                (byte)Math.Round(HueToRgb(p, q, hue / 360.0) * 255),
                (byte)Math.Round(HueToRgb(p, q, hue / 360.0 - 1.0 / 3.0) * 255));
        }

        private static double HueToRgb(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6.0) return p + (q - p) * 6 * t;
            if (t < 1.0 / 2.0) return q;
            if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6;
            return p;
        }

        private static Color Blend(Color a, Color b, double ratio)
        {
            return Color.FromRgb(
                (byte)Math.Round(a.R * (1 - ratio) + b.R * ratio),
                (byte)Math.Round(a.G * (1 - ratio) + b.G * ratio),
                (byte)Math.Round(a.B * (1 - ratio) + b.B * ratio));
        }

        private static Color Mix(Color a, Color b)
        {
            return Color.FromRgb((byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2));
        }

        // ===== 核心：ThemeRefresh =====
        public static void Refresh()
        {
            int adj = Light;

            Color1 = FromHsl(Hue, Sat * 0.2, 25 + adj * 0.3);
            Color2 = FromHsl(Hue, Sat, 45 + adj);
            Color3 = FromHsl(Hue, Sat, 55 + adj);
            Color4 = FromHsl(Hue, Sat, 65 + adj);
            Color5 = FromHsl(Hue, Sat, 80 + adj * 0.4);
            Color6 = FromHsl(Hue, Sat, 91 + adj * 0.1);
            Color7 = FromHsl(Hue, Sat, 95);
            Color8 = FromHsl(Hue, Sat, 97);

            // ColorBg0 = Color4 * 0.4 + Color5 * 0.4 + Gray4 * 0.2
            ColorBg0 = Color.FromRgb(
                (byte)Math.Round(Color4.R * 0.4 + Color5.R * 0.4 + Gray4.R * 0.2),
                (byte)Math.Round(Color4.G * 0.4 + Color5.G * 0.4 + Gray4.G * 0.2),
                (byte)Math.Round(Color4.B * 0.4 + Color5.B * 0.4 + Gray4.B * 0.2));
            ColorBg1 = Color.FromArgb(190, Color7.R, Color7.G, Color7.B);

            Push();
            var handler = Changed;
            if (handler != null) handler();
        }

        /// <summary>把颜色写入全局资源，所有 DynamicResource 引用的控件会立即跟着变。</summary>
        private static void Push()
        {
            var res = Application.Current.Resources;
            if (res == null) return;

            res["ColorObject1"] = Color1;
            res["ColorObject2"] = Color2;
            res["ColorObject3"] = Color3;
            res["ColorObject4"] = Color4;
            res["ColorObject5"] = Color5;
            res["ColorObject6"] = Color6;
            res["ColorObject7"] = Color7;
            res["ColorObject8"] = Color8;
            res["ColorObjectBg0"] = ColorBg0;
            res["ColorObjectBg1"] = ColorBg1;

            res["ColorBrush1"] = Freeze(new SolidColorBrush(Color1));
            res["ColorBrush2"] = Freeze(new SolidColorBrush(Color2));
            res["ColorBrush3"] = Freeze(new SolidColorBrush(Color3));
            res["ColorBrush4"] = Freeze(new SolidColorBrush(Color4));
            res["ColorBrush5"] = Freeze(new SolidColorBrush(Color5));
            res["ColorBrush6"] = Freeze(new SolidColorBrush(Color6));
            res["ColorBrush7"] = Freeze(new SolidColorBrush(Color7));
            res["ColorBrush8"] = Freeze(new SolidColorBrush(Color8));
            res["ColorBrushBg0"] = Freeze(new SolidColorBrush(ColorBg0));
            res["ColorBrushBg1"] = Freeze(new SolidColorBrush(ColorBg1));
            res["ColorBrushSemiTransparent"] = Freeze(new SolidColorBrush(Color.FromArgb(1, Color8.R, Color8.G, Color8.B)));
        }

        private static SolidColorBrush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        /// <summary>顶栏三段渐变（ThemeRefreshMain 的顶部条部分）。</summary>
        public static LinearGradientBrush TitleBarBrush()
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue - Delta, Sat, 48 + Light), 0));
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue, Sat, 54 + Light), 0.5));
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue + Delta, Sat, 48 + Light), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>主界面背景：彩色渐变或 #F5F5F5（UiBackgroundColorful）。</summary>
        public static Brush FormBrush()
        {
            if (!Colorful) return new SolidColorBrush(Color.FromRgb(245, 245, 245));

            var brush = new LinearGradientBrush { StartPoint = new Point(0.9, 0), EndPoint = new Point(0.1, 1) };
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue - 15, Sat * 0.8, 91), -0.1));
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue, Sat * 0.8, 91), 0.4));
            brush.GradientStops.Add(new GradientStop(FromHsl(Hue + 15, Sat * 0.8, 91), 1.1));
            brush.Freeze();
            return brush;
        }

        /// <summary>窗口不透明度：PCL 的 0.4 + v / 1000。</summary>
        public static double WindowOpacity
        {
            get { return Math.Min(1.0, 0.4 + Transparent / 1000.0); }
        }


        /// <summary>按 PCL 的资源键取画刷（ColorBrush1~8、ColorBrushGray1~8 等）。</summary>
        public static Brush BrushOf(string key)
        {
            var app = Application.Current;
            if (app == null) return null;
            return app.TryFindResource(key) as Brush;
        }

        /// <summary>按 PCL 的资源键取颜色（ColorObject1~8 等）。</summary>
        public static Color ColorOf(string key, Color fallback)
        {
            var app = Application.Current;
            if (app == null) return fallback;
            object value = app.TryFindResource(key);
            return value is Color ? (Color)value : fallback;
        }

        /// <summary>预设主题（对应 PCL 的主题列表，参数为 色相/饱和度/亮度微调/顶栏色相差）。</summary>
        public static readonly (string Name, int Hue, int Sat, int Light, int Delta)[] Presets =
        {
            ("默认蓝", 218, 96, 0, 0),
            ("甜柠青", 180, 80, 6, 20),
            ("小草绿", 145, 70, 0, 0),
            ("菠萝黄", 45, 85, -2, 0),
            ("橡木棕", 28, 55, 0, 0),
            ("铁杆粉", 335, 75, 0, 0),
            ("神秘紫", 265, 62, 0, 0),
            ("活跃橙", 22, 92, 0, 0)
        };
    }
}
