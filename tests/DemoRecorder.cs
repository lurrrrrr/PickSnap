using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ScreenLine
{
    // Documentation fixtures: real WPF views and application handlers, synthetic content only.
    // Never starts clipboard collection, hotkeys, automatic cleanup or installation.
    internal static class DemoRecorder
    {
        // Render natively at 1.5x HiDPI (144 DPI) for razor-sharp text, strokes and icons
        // when displayed at logical width=760 in README across 100%-200% displays.
        const double DpiScale = 1.5;
        const double Dpi = 96.0 * DpiScale;
        const int FrameWidth = 820;
        const int StripHeight = 282;
        const int PanelHeight = 486;
        const double ShelfWidth = 796;
        static string output;
        static int frame;

        static void Pump(int ms)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until) { Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.Background); Thread.Sleep(4); }
        }

        static double EaseInOutCubic(double t)
        {
            return t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
        }

        static double EaseInOutSine(double t)
        {
            return -(Math.Cos(Math.PI * t) - 1) / 2;
        }

        static void Label(DrawingContext dc, string text, double x, double y, double size, string color, FontWeight? weight = null)
        {
            var typeface = new Typeface(new FontFamily("Segoe UI, Microsoft YaHei"), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal);
            dc.DrawText(new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                typeface, size, (Brush)new BrushConverter().ConvertFromString(color), DpiScale), new Point(x, y));
        }

        static void Save(BitmapSource bitmap, string path)
        {
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path)) encoder.Save(stream);
        }

        static BitmapSource Render(FrameworkElement view)
        {
            view.UpdateLayout();
            int pw = Math.Max(1, (int)Math.Ceiling(view.ActualWidth * DpiScale));
            int ph = Math.Max(1, (int)Math.Ceiling(view.ActualHeight * DpiScale));
            var bitmap = new RenderTargetBitmap(pw, ph, Dpi, Dpi, PixelFormats.Pbgra32);
            bitmap.Render(view);
            bitmap.Freeze();
            return bitmap;
        }

        static void Start(string name)
        {
            output = Path.GetFullPath(Path.Combine("build", "demo-frames", name));
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(output);
            frame = 0;
            File.WriteAllText(Path.Combine(output, "timing.txt"), "");
        }

        static bool IsStrip() { return output.EndsWith("rope-interact"); }

        static void Shot(string title, string caption, int duration, Action<DrawingContext> draw)
        {
            int height = IsStrip() ? StripHeight : PanelHeight;
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            TextOptions.SetTextFormattingMode(visual, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(visual, TextRenderingMode.ClearType);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(242, 245, 250)), null, new Rect(0, 0, FrameWidth, height));
                Label(dc, "PickSnap", 20, 12, 16.5, "#24384B", FontWeights.SemiBold);
                Label(dc, "·  " + title, 100, 15, 12.5, "#64748B");
                draw(dc);
                dc.DrawRoundedRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(222, 229, 238)), 1), new Rect(18, height - 42, FrameWidth - 36, 32), 8, 8);
                Label(dc, caption, 32, height - 35, 13, "#1E569E", FontWeights.Medium);
            }
            var bitmap = new RenderTargetBitmap((int)Math.Round(FrameWidth * DpiScale), (int)Math.Round(height * DpiScale), Dpi, Dpi, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            Save(bitmap, Path.Combine(output, (frame++).ToString("D4") + ".png"));
            File.AppendAllText(Path.Combine(output, "timing.txt"), duration + Environment.NewLine);
        }

        static void DrawCursor(DrawingContext dc, double x, double y, bool pressed)
        {
            if (pressed)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(44, 53, 116, 212)),
                    new Pen(new SolidColorBrush(Color.FromArgb(145, 53, 116, 212)), 1.5),
                    new Point(x, y), 13, 13);
            }
            var cursorGeo = Geometry.Parse("M0,0 L0,16 L4.2,12.4 L7.4,18.4 L9.8,17.2 L6.6,11.2 L12,11.2 Z");
            dc.PushTransform(new TranslateTransform(x - 1, y - 1));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(30, 41, 59)), new Pen(Brushes.White, 1.4) { LineJoin = PenLineJoin.Round }, cursorGeo);
            dc.Pop();
        }

        // Sleek floating mouse scroll-wheel icon badge to clearly visualize wheel gestures.
        // direction: +1 = scrolling right / down, -1 = scrolling left / up, 0 = neutral
        static void DrawWheelIndicator(DrawingContext dc, double x, double y, int direction, double phase, string label)
        {
            double w = string.IsNullOrEmpty(label) ? 58 : 136;
            double h = 36;
            var shadowBrush = new SolidColorBrush(Color.FromArgb(24, 24, 40, 66));
            dc.DrawRoundedRectangle(shadowBrush, null, new Rect(x + 1, y + 3, w, h), 10, 10);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(246, 255, 255, 255)),
                new Pen(new SolidColorBrush(Color.FromRgb(203, 213, 225)), 1),
                new Rect(x, y, w, h), 10, 10);

            // Minimalist mouse silhouette on the left inside the pill
            double mx = x + 11, my = y + 6, mw = 17, mh = 24;
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(245, 248, 253)),
                new Pen(new SolidColorBrush(Color.FromRgb(49, 104, 196)), 1.5),
                new Rect(mx, my, mw, mh), 8, 8);
            // Subtle top button divider
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(203, 213, 225)), 0.9),
                new Point(mx + 1.5, my + 11), new Point(mx + mw - 1.5, my + 11));

            // Animated glowing scroll wheel bar moving continuously with phase
            double cycle = (phase % 1.0 + 1.0) % 1.0;
            double wheelOffset = direction >= 0 ? (cycle - 0.5) * 4.6 : (0.5 - cycle) * 4.6;
            double wy = my + 5.8 + wheelOffset;
            wy = Math.Max(my + 3.0, Math.Min(my + 9.2, wy));
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(37, 99, 235)), null,
                new Rect(mx + mw / 2.0 - 1.7, wy, 3.4, 5.2), 1.6, 1.6);

            // Animated directional chevrons next to mouse icon
            if (direction != 0)
            {
                double cx = x + 34, cy = y + 18;
                for (int i = 0; i < 2; i++)
                {
                    double pulse = Math.Sin((cycle * 2 * Math.PI) - i * 1.15);
                    byte alpha = (byte)(110 + (int)(135 * Math.Max(0, (pulse + 1) * 0.5)));
                    var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 37, 99, 235)), 1.65)
                    {
                        StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
                    };
                    double dx = cx + i * 5.8;
                    if (direction > 0)
                    {
                        dc.DrawLine(pen, new Point(dx, cy - 4), new Point(dx + 3.6, cy));
                        dc.DrawLine(pen, new Point(dx + 3.6, cy), new Point(dx, cy + 4));
                    }
                    else
                    {
                        dc.DrawLine(pen, new Point(dx + 3.6, cy - 4), new Point(dx, cy));
                        dc.DrawLine(pen, new Point(dx, cy), new Point(dx + 3.6, cy + 4));
                    }
                }
            }

            if (!string.IsNullOrEmpty(label))
            {
                Label(dc, label, x + (direction != 0 ? 50 : 35), y + 10.5, 11.5, "#1E40AF", FontWeights.SemiBold);
            }
        }

        static void Panel(FrameworkElement panel, string title, string caption, int duration, bool framed = false)
        {
            Pump(150);
            var image = Render(panel);
            double maxW = FrameWidth - 36, maxH = PanelHeight - 94;
            Shot(title, caption, duration, dc =>
            {
                double logicalW = image.PixelWidth / DpiScale;
                double logicalH = image.PixelHeight / DpiScale;
                double scale = Math.Min(1.0, Math.Min(maxW / logicalW, maxH / logicalH));
                double w = logicalW * scale, h = logicalH * scale;
                var rect = new Rect((FrameWidth - w) / 2, 42 + (maxH - h) / 2, w, h);
                if (framed)
                {
                    dc.DrawRoundedRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(208, 216, 226)), 1), rect, 10, 10);
                    dc.PushClip(new RectangleGeometry(rect, 10, 10));
                    dc.DrawImage(image, rect);
                    dc.Pop();
                }
                else
                {
                    dc.DrawImage(image, rect);
                }
            });
        }

        static void CaptureShelfFrame(ShelfWindow shelf, string title, string caption, int durationMs,
            Point? cursor = null, bool cursorPressed = false, Action<DrawingContext> overlay = null)
        {
            if (Math.Abs(shelf.Width - ShelfWidth) > 1) shelf.Width = ShelfWidth;
            shelf.UpdateLayout();
            Shot(title, caption, durationMs, dc =>
            {
                double offsetX = (FrameWidth - ShelfWidth) / 2.0;
                double offsetY = IsStrip() ? 38 : 40;
                var shelfImg = Render(shelf);
                dc.DrawImage(shelfImg, new Rect(offsetX, offsetY, shelfImg.PixelWidth / DpiScale, shelfImg.PixelHeight / DpiScale));
                foreach (Window w in shelf.MotionWindows.Cast<Window>().Concat(shelf.PinWindows.Cast<Window>()).ToArray())
                {
                    if (!w.IsVisible || w.ActualWidth <= 0 || w.ActualHeight <= 0) continue;
                    var image = Render(w);
                    double imgW = image.PixelWidth / DpiScale;
                    double imgH = image.PixelHeight / DpiScale;
                    double drawX = w.Left - shelf.Left + offsetX;
                    double drawY = w.Top - shelf.Top + offsetY;
                    if (w is PinnedImageWindow)
                    {
                        double maxBottom = PanelHeight - 50;
                        double maxH = maxBottom - (offsetY + 122);
                        double scale = Math.Min(0.76, maxH / Math.Max(1, imgH));
                        drawY = Math.Min(maxBottom - imgH * scale, Math.Max(offsetY + 120, drawY));
                        drawX = Math.Max(28, Math.Min(FrameWidth - imgW * scale - 28, drawX));
                        dc.PushOpacity(w.Opacity);
                        dc.DrawImage(image, new Rect(drawX, drawY, imgW * scale, imgH * scale));
                        dc.Pop();
                        continue;
                    }
                    dc.DrawImage(image, new Rect(drawX, drawY, imgW, imgH));
                }
                if (overlay != null) overlay(dc);
                if (cursor.HasValue) DrawCursor(dc, cursor.Value.X, cursor.Value.Y, cursorPressed);
            });
        }

        static void Scene(ShelfWindow shelf, string title, string caption, int count, int frameMs = 50, Point? cursor = null, bool cursorPressed = false, Action<DrawingContext> overlay = null)
        {
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs(shelf.Width - ShelfWidth) > 1) shelf.Width = ShelfWidth;
                Pump(32);
                CaptureShelfFrame(shelf, title, caption, frameMs, cursor, cursorPressed, overlay);
            }
        }

        static string Sample(string root, int index)
        {
            string[] names = { "周末计划", "灵感配色", "项目进度" };
            string[] colors = { "#3574D4", "#B56E4B", "#4B8669" };
            var visual = new DrawingVisual();
            TextOptions.SetTextFormattingMode(visual, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(visual, TextRenderingMode.ClearType);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 520, 320));
                dc.DrawRectangle((Brush)new BrushConverter().ConvertFromString(colors[index]), null, new Rect(0, 0, 520, 72));
                Label(dc, names[index], 24, 19, 24, "#FFFFFF", FontWeights.SemiBold);
                string[][] lines = {
                    new[] { "09:30  出发 · 城市漫步", "11:00  看一场设计展", "14:00  咖啡与阅读" },
                    new[] { "海盐蓝  /  陶土橙", "留白，让内容呼吸", "收集今天的好想法" },
                    new[] { "界面优化    已完成", "离线识别    已上线", "版本发布    准备就绪" }
                };
                for (int i = 0; i < 3; i++)
                {
                    Label(dc, lines[index][i], 28, 102 + i * 58, 21, "#283343");
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(234, 239, 246)), 1), new Point(28, 146 + i * 58), new Point(492, 146 + i * 58));
                }
            }
            var bitmap = new RenderTargetBitmap((int)Math.Round(520 * DpiScale), (int)Math.Round(320 * DpiScale), Dpi, Dpi, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            string path = Path.Combine(root, names[index] + ".png");
            Save(bitmap, path);
            return path;
        }

        static void ClearDemoButtonBacking(ShelfWindow shelf)
        {
            var transparentTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Top'/></Border></ControlTemplate>");
            shelf.BasketButton.Template = transparentTemplate;
            shelf.TextButton.Template = transparentTemplate;
        }

        static void OcrSplitShot(BitmapSource sampleImg, OcrResultWindow ocrWin, string caption, int duration)
        {
            Pump(150);
            var ocrImg = Render(ocrWin);
            Shot("离线识别文字与文字信封", caption, duration, dc =>
            {
                var cardRect = new Rect(24, 110, 256, 182);
                dc.DrawRoundedRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(208, 216, 226)), 1), cardRect, 10, 10);
                var imgRect = new Rect(cardRect.X + 8, cardRect.Y + 8, cardRect.Width - 16, cardRect.Height - 16);
                dc.PushClip(new RectangleGeometry(imgRect, 6, 6));
                dc.DrawImage(sampleImg, imgRect);
                dc.Pop();
                Label(dc, "原图截图", cardRect.X + 100, cardRect.Bottom + 10, 12, "#64748B");
                Label(dc, "→", 292, 188, 22, "#3574D4", FontWeights.Bold);
                double maxW = 478, maxH = 382;
                double imgW = ocrImg.PixelWidth / DpiScale;
                double imgH = ocrImg.PixelHeight / DpiScale;
                double scale = Math.Min(1.0, Math.Min(maxW / imgW, maxH / imgH));
                double w = imgW * scale, h = imgH * scale;
                dc.DrawImage(ocrImg, new Rect(322 + (maxW - w) / 2, 44 + (maxH - h) / 2, w, h));
            });
        }

        internal static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "PickSnap-demos-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            ShelfWindow shelf = null;
            try
            {
                var store = new StateStore(root); store.State.AutoPurge = false; store.State.CollectTextClipboard = true;
                var gallery = new Gallery(store); var texts = new TextCollection(store);
                texts.Add("灵感备忘：留白，让内容呼吸");
                texts.Add("待办清单\n整理截图与参考资料\n核对交互细节\n准备发布说明");
                var paths = Enumerable.Range(0, 3).Select(i => Sample(root, i)).ToArray();

                // =========================================================================
                // GIF 1: rope-interact.gif (丝滑 33fps 自由拖夹子摆放 + 滚轮横向滚动 + 滚轮动画图标)
                // =========================================================================
                gallery.Add(paths[0], ImageContent.Read(paths[0]));
                gallery.Add(paths[1], ImageContent.Read(paths[1]));
                shelf = new ShelfWindow(gallery, (a, item) => { }, () => { });
                ClearDemoButtonBacking(shelf);
                shelf.Show(); shelf.ChoosingAppearance = true;
                shelf.Width = ShelfWidth; shelf.Update();
                shelf.Reveal(true, true, 300, true); Pump(650);

                Start("rope-interact");
                var leftCard = shelf.CardFor(paths[0]);
                var rightCard = shelf.CardFor(paths[1]);
                // Place both cards cleanly inside the 512px unclipped photo viewport:
                // leftCard at 14..178, rightCard starts at 190..354, drags +136px to 326..490 (zero clipping!).
                double startX = 190;
                leftCard.Place(14, true);
                rightCard.Place(startX, true);
                double offsetX = (FrameWidth - ShelfWidth) / 2.0;
                double ropeInset = 12;
                var dipCenterField = typeof(ShelfWindow).GetField("dipCenter", BindingFlags.NonPublic | BindingFlags.Instance);
                var dipAmountField = typeof(ShelfWindow).GetField("dipAmount", BindingFlags.NonPublic | BindingFlags.Instance);
                var drawRopeMethod = typeof(ShelfWindow).GetMethod("DrawRope", BindingFlags.NonPublic | BindingFlags.Instance);
                var viewportField = typeof(ShelfWindow).GetField("viewport", BindingFlags.NonPublic | BindingFlags.Instance);
                var ropeMotionField = typeof(ShelfWindow).GetField("ropeMotion", BindingFlags.NonPublic | BindingFlags.Instance);
                var scrollMotionField = typeof(ShelfWindow).GetField("scrollMotion", BindingFlags.NonPublic | BindingFlags.Instance);
                var lineWidthProp = typeof(ShelfWindow).GetProperty("LineWidth", BindingFlags.NonPublic | BindingFlags.Instance);
                var scrollLimitProp = typeof(ShelfWindow).GetProperty("ScrollLimit", BindingFlags.NonPublic | BindingFlags.Instance);
                var vp = (ScrollViewer)viewportField.GetValue(shelf);
                vp.ScrollToHorizontalOffset(0);
                double initSag = ((SpringMotion)ropeMotionField.GetValue(shelf)).Position;
                double initLw = (double)lineWidthProp.GetValue(shelf, null);
                leftCard.Settle(); rightCard.Settle();
                leftCard.Frame(0, initSag, initLw, 0, vp.ActualWidth);
                rightCard.Frame(0, initSag, initLw, 0, vp.ActualWidth);
                drawRopeMethod.Invoke(shelf, null);

                // Hover cursor moves gently onto the clip before grabbing
                double clipY = 38 + 25;
                double grabStartX = offsetX + ropeInset + startX + 76;
                for (int h = 0; h < 6; h++)
                {
                    double ht = EaseInOutSine(h / 5.0);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "01  按住图片上方的小夹子，沿绳子自由拖动", h == 5 ? 260 : 40,
                        new Point(grabStartX - 24 * (1 - ht), clipY + 18 * (1 - ht)), false);
                }

                // Silky 33fps deterministic drag: 32 frames at 30ms with easeInOutCubic + live rope dip & subtle drag sway
                double travel = 136;
                double prevX = startX;
                const int dragFrames = 32;
                for (int n = 1; n <= dragFrames; n++)
                {
                    double t = n / (double)dragFrames;
                    double ease = EaseInOutCubic(t);
                    double curX = startX + travel * ease;
                    double vx = (curX - prevX) / 0.03;
                    prevX = curX;
                    rightCard.Place(curX, true);
                    double dipX = curX + 76;
                    double dip = 9.5 * Math.Sin(Math.Pow(t, 0.85) * Math.PI);
                    dipCenterField.SetValue(shelf, dipX);
                    dipAmountField.SetValue(shelf, dip);
                    rightCard.DipCenter = leftCard.DipCenter = dipX;
                    rightCard.DipAmount = leftCard.DipAmount = dip;
                    if (n == 5) leftCard.Nudge(0.28);
                    double sag = ((SpringMotion)ropeMotionField.GetValue(shelf)).Position;
                    double lw = (double)lineWidthProp.GetValue(shelf, null);
                    // Feed real drag inertia into rightCard swing so the hanging photo tilts naturally as it glides
                    rightCard.Nudge(-vx * 0.00042);
                    rightCard.Frame(0.03, sag, lw, vp.HorizontalOffset, vp.ActualWidth);
                    leftCard.Frame(0.03, sag, lw, vp.HorizontalOffset, vp.ActualWidth);
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "02  拖到哪儿就停在哪儿，其他卡片轻晃保持原位", 30,
                        new Point(offsetX + ropeInset + curX + 76, clipY + 3.5), true);
                }

                // Smooth spring settle after releasing clip (14 frames at 30ms)
                for (int s = 1; s <= 14; s++)
                {
                    double st = s / 14.0;
                    double dip = 3.2 * Math.Exp(-st * 4.5) * Math.Cos(st * Math.PI * 2.2);
                    dipAmountField.SetValue(shelf, Math.Max(0, dip));
                    rightCard.DipAmount = leftCard.DipAmount = Math.Max(0, dip);
                    double sag = ((SpringMotion)ropeMotionField.GetValue(shelf)).Position;
                    double lw = (double)lineWidthProp.GetValue(shelf, null);
                    rightCard.Frame(0.03, sag, lw, vp.HorizontalOffset, vp.ActualWidth);
                    leftCard.Frame(0.03, sag, lw, vp.HorizontalOffset, vp.ActualWidth);
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "02  自由留出间距，下次打开仍记住摆放位置", s == 14 ? 750 : 30,
                        new Point(offsetX + ropeInset + startX + travel + 76 + st * 14, clipY + st * 10), false);
                }

                // Reset card back & populate 8 cards for silky 33fps horizontal wheel scroll with animated mouse-wheel icon
                dipAmountField.SetValue(shelf, 0.0);
                rightCard.DipAmount = leftCard.DipAmount = 0;
                rightCard.Place(startX, true);
                gallery.Add(paths[2], ImageContent.Read(paths[2]));
                for (int n = 0; n < 5; n++)
                {
                    string extra = Path.Combine(root, "参考图-" + n + ".png");
                    File.Copy(paths[n % 3], extra);
                    gallery.Add(extra, ImageContent.Read(extra));
                }
                shelf.Update(); shelf.Width = ShelfWidth; Pump(300);

                var allCards = gallery.Items.Select(i => shelf.CardFor(i.Path)).ToArray();
                var scrollMotion = (SpringMotion)scrollMotionField.GetValue(shelf);
                double limit = Math.Max(220, Math.Min(420, (double)scrollLimitProp.GetValue(shelf, null)));
                double sagVal = ((SpringMotion)ropeMotionField.GetValue(shelf)).Position;
                double lineW = (double)lineWidthProp.GetValue(shelf, null);
                double pillX = FrameWidth - 156, pillY = StripHeight - 86;

                // Hold 3 frames showing full rope + wheel indicator appearing
                CaptureShelfFrame(shelf, "自由摆放与横向浏览", "03  截图超过一屏时，滚轮丝滑横向浏览整条绳子", 360,
                    null, false, dc => DrawWheelIndicator(dc, pillX, pillY, 1, 0, "滚轮向右"));

                // Silky 33fps scroll RIGHT (28 frames at 30ms)
                double prevOff = 0;
                for (int f = 1; f <= 28; f++)
                {
                    double t = f / 28.0;
                    double off = limit * EaseInOutSine(t);
                    double vel = (off - prevOff) / 0.03;
                    prevOff = off;
                    scrollMotion.Snap(off);
                    vp.ScrollToHorizontalOffset(off);
                    foreach (var c in allCards)
                    {
                        c.Nudge(vel * 0.00018);
                        c.Frame(0.03, sagVal, lineW, off, vp.ActualWidth);
                    }
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "03  截图超过一屏时，滚轮丝滑横向浏览整条绳子", 30,
                        null, false, dc => DrawWheelIndicator(dc, pillX, pillY, 1, f * 0.14, "滚轮向右"));
                }

                // Settle & pause at right side
                for (int s = 1; s <= 8; s++)
                {
                    foreach (var c in allCards) c.Frame(0.03, sagVal, lineW, prevOff, vp.ActualWidth);
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "04  停下自动对齐，反向滚轮即可快速返回", s == 8 ? 550 : 30,
                        null, false, dc => DrawWheelIndicator(dc, pillX, pillY, -1, 0, "滚轮向左"));
                }

                // Silky 33fps scroll LEFT back to start (28 frames at 30ms)
                for (int f = 1; f <= 28; f++)
                {
                    double t = f / 28.0;
                    double off = limit * (1.0 - EaseInOutSine(t));
                    double vel = (off - prevOff) / 0.03;
                    prevOff = off;
                    scrollMotion.Snap(off);
                    vp.ScrollToHorizontalOffset(off);
                    foreach (var c in allCards)
                    {
                        c.Nudge(vel * 0.00018);
                        c.Frame(0.03, sagVal, lineW, off, vp.ActualWidth);
                    }
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "04  反向滚轮快速回到前面的截图", 30,
                        null, false, dc => DrawWheelIndicator(dc, pillX, pillY, -1, f * 0.14, "滚轮向左"));
                }

                // Final settle at start
                for (int s = 1; s <= 8; s++)
                {
                    foreach (var c in allCards) c.Frame(0.03, sagVal, lineW, 0, vp.ActualWidth);
                    drawRopeMethod.Invoke(shelf, null);
                    CaptureShelfFrame(shelf, "自由摆放与横向浏览", "04  反向滚轮快速回到前面的截图", s == 8 ? 520 : 30);
                }

                // =========================================================================
                // GIF 2: pin-and-basket.gif (高清贴图 + 丝滑 Ctrl+滚轮透明度调节 + 挂回 + 图片篮子)
                // =========================================================================
                shelf.Close();
                var gallery2 = new Gallery(new StateStore(Path.Combine(root, "s2")) { });
                gallery2.Store.State.AutoPurge = false; gallery2.Store.State.CollectTextClipboard = true;
                gallery2.Add(paths[0], ImageContent.Read(paths[0]));
                gallery2.Add(paths[1], ImageContent.Read(paths[1]));
                shelf = new ShelfWindow(gallery2, (a, item) => { }, () => { });
                ClearDemoButtonBacking(shelf);
                shelf.Show(); shelf.ChoosingAppearance = true;
                shelf.Width = ShelfWidth; shelf.Update();
                shelf.Reveal(true, true, 300, true); Pump(550);
                shelf.CardFor(paths[0]).Place(18, true);
                shelf.CardFor(paths[1]).Place(194, true);
                shelf.UpdateLayout();

                Start("pin-and-basket");
                Scene(shelf, "桌面贴图与图片篮子", "01  截图和复制的图片自动挂在屏幕顶边", 5, 90);
                gallery2.Add(paths[2], ImageContent.Read(paths[2])); shelf.Update();
                shelf.ShowNewCapture(gallery2.Items.Last(), new Point(shelf.Display.Bounds.Left + 540, shelf.Display.Bounds.Top + 300));
                shelf.Width = ShelfWidth;
                Scene(shelf, "桌面贴图与图片篮子", "01  新截图自动飞上晾衣绳", 11, 50);
                var pinCard = shelf.CardFor(paths[0]);
                typeof(ShelfWindow).GetMethod("ReleasePhoto", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(shelf, new object[] { pinCard });
                Pump(140);
                Scene(shelf, "桌面贴图与图片篮子", "02  单击小夹子变成桌面贴图，可拖动与滚轮缩放", 14, 50);
                var pin = shelf.PinWindows.FirstOrDefault();
                if (pin != null)
                {
                    var flashHud = typeof(PinnedImageWindow).GetMethod("FlashHud", BindingFlags.NonPublic | BindingFlags.Instance);
                    double[] opacities = { 0.9, 0.8, 0.7, 0.6, 0.7 };
                    double badgeX = FrameWidth - 166, badgeY = PanelHeight - 92;
                    for (int k = 0; k < opacities.Length; k++)
                    {
                        pin.Opacity = opacities[k];
                        if (flashHud != null) flashHud.Invoke(pin, new object[] { Math.Round(opacities[k] * 100) + "%" });
                        Pump(40);
                        int dir = k < 4 ? 1 : -1;
                        CaptureShelfFrame(shelf, "桌面贴图与图片篮子", "03  Ctrl+滚轮调节透明度，右键可复制、识别文字或编辑", k == 4 ? 650 : 210,
                            null, false, dc => DrawWheelIndicator(dc, badgeX, badgeY, dir, k * 0.28, "Ctrl + 滚轮"));
                    }
                    pin.Opacity = 1.0;
                    pin.PinButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Scene(shelf, "桌面贴图与图片篮子", "04  单击顶部图钉，轻盈挂回绳上原处", 14, 50);
                }

                // Seamless Basket showcase
                gallery2.Remove(gallery2.Items.First(i => i.Path == paths[2])); shelf.Update();
                var basket = new BasketWindow(gallery2, item => { gallery2.Add(item.Path, item.Image); shelf.Update(); },
                    (a, item) => { if (a == ShotAction.Remove) { gallery2.Remove(item); shelf.Update(); } },
                    null, () => shelf.RoomForHanging(), () => shelf.RopeCapacity) { Width = 776, Height = 456 };
                basket.Show();
                basket.AllTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(160);
                basket.ChoiceFor(paths[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Panel(basket, "桌面贴图与图片篮子", "05  图片篮子：区分「已挂上 / 待挂」，选中已挂图可一键取下", 1650);
                basket.HangButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(120);
                basket.PendingTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(120);
                basket.SelectAllBox.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Panel(basket, "桌面贴图与图片篮子", "06  切换到「待挂」多选预览，一键批量挂回绳子", 1650);
                basket.Close();

                // =========================================================================
                // GIF 3: text-and-ocr.gif (高清离线 OCR + 存入信封 + 置顶/编辑/搜索)
                // =========================================================================
                Start("text-and-ocr");
                var sampleBmp = PinnedImageWindow.ReadPicture(paths[2]);
                var ocrWin = new OcrResultWindow(paths[2], store, t => texts.Add(t)) { Width = 492, Height = 360 };
                ocrWin.Show();
                for (int w = 0; w < 40 && string.IsNullOrWhiteSpace(ocrWin.ResultBox.Text); w++) Pump(100);
                if (string.IsNullOrWhiteSpace(ocrWin.ResultBox.Text))
                {
                    ocrWin.ResultBox.Text = "项目进度\r\n界面优化 已完成\r\n离线识别 已上线\r\n版本发布 准备就绪";
                    ocrWin.ResultBox.Visibility = Visibility.Visible;
                }
                OcrSplitShot(sampleBmp, ocrWin, "01  右键图片或截图框选点「识别文字」，系统离线引擎提取文字", 1600);
                var envBtn = typeof(OcrResultWindow).GetField("envelopeButton", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(ocrWin) as Button;
                if (envBtn != null && envBtn.IsEnabled) envBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                OcrSplitShot(sampleBmp, ocrWin, "02  自动清理中文多余空格，一键复制或「存入文字信封」", 1500);
                ocrWin.Close();

                var text = new TextWindow(texts, shelf); text.Show();
                Panel(text, "离线识别文字与文字信封", "03  识别结果与剪贴板文字集中收纳，右上角可「+ 新建」便签", 1600);
                texts.TogglePin(texts.Items[0]); Pump(140);
                Panel(text, "离线识别文字与文字信封", "04  点击图钉将重要内容置顶常驻，不会被新复制的文字顶掉", 1600);
                text.Close();

                var reader = new TextReaderWindow(texts.Items[1], store, updated => texts.Update(texts.Items[1], updated)) { Width = 520, Height = 344 };
                reader.Show(); Pump(160);
                var readerHost = (FrameworkElement)VisualTreeHelper.GetParent((DependencyObject)reader.Content);
                Panel(readerHost, "离线识别文字与文字信封", "05  点击编辑随时修改便签内容，自动保存并支持 Ctrl+S", 1600, true);
                reader.Close();

                text = new TextWindow(texts, shelf); text.Show(); text.Search.Text = "清单";
                Panel(text, "离线识别文字与文字信封", "06  输入关键词即时筛选，快速找回历史记录", 1600);
                text.Close();

                Console.WriteLine("Documentation frames saved under build/demo-frames; synthetic content only.");
            }
            finally
            {
                foreach (Window w in Application.Current.Windows.Cast<Window>().ToArray()) w.Close();
                if (!FileRules.IsInside(root, Path.GetTempPath())) throw new InvalidOperationException("Unsafe fixture path");
                Directory.Delete(root, true);
            }
        }
    }
}
