using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace ScreenLine
{
    internal sealed class PinnedImageWindow : Window
    {
        public CaptureItem Item;
        internal readonly Border Frame = new Border();
        internal readonly Button PinButton = new Button();
        readonly Thumbtack pin = new Thumbtack();
        readonly TranslateTransform pinLift = new TranslateTransform(0, -6);
        readonly TranslateTransform paperLift = new TranslateTransform();
        readonly Image photo = new Image();
        readonly Border hudBadge;
        readonly TextBlock hudText = new TextBlock { FontFamily = LightTheme.UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
        readonly System.Windows.Threading.DispatcherTimer hudTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        readonly Action<ShotAction, CaptureItem> act;
        readonly RotateTransform turn = new RotateTransform();
        readonly ScaleTransform zoom = new ScaleTransform();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly double startWidth, startHeight, initialTilt;
        BitmapSource bitmap;
        IntPtr handle;
        readonly Point fallStart, landing;
        readonly Forms.Screen display;
        readonly double displayScale;
        Point anchor, moveStart, anchorStart;
        double pictureScale, dropStarted = -1;
        int placedLeft = int.MinValue, placedTop = int.MinValue, placedWidth, placedHeight;
        bool moving, rendering, returning;
        public Rect ReturnBounds { get; private set; }
        public BitmapSource Picture { get { return bitmap; } }

        public PinnedImageWindow(CaptureItem item, Rect origin, double tilt, BitmapSource picture, LineTheme theme, int colorIndex, Action<ShotAction, CaptureItem> act = null, bool stayAtOrigin = false)
        {
            Item = item;
            this.act = act;
            initialTilt = tilt;
            var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(origin.X + origin.Width / 2), (int)origin.Y));
            double dpi = WindowsNative.MonitorScale(screen);
            display = screen; displayScale = dpi;
            startWidth = Math.Max(1, origin.Width / dpi - 14);
            startHeight = Math.Max(1, origin.Height / dpi - 14);
            anchor = fallStart = new Point(origin.X + origin.Width / 2, origin.Y - 7 * dpi);
            Title = "桌面贴图 · " + Path.GetFileName(item.Path);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowActivated = false;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;
            Frame.Margin = new Thickness(12, 24, 12, 12);
            Frame.Padding = new Thickness(6);
            Frame.Background = LightTheme.Brush("#FFFFFF");
            Frame.BorderBrush = LightTheme.Brush("#DCE1E9");
            Frame.BorderThickness = new Thickness(1);
            Frame.CornerRadius = new CornerRadius(12);
            Frame.Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = 0.2 };
            Frame.CacheMode = new BitmapCache { RenderAtScale = dpi };
            Frame.RenderTransformOrigin = new Point(0.5, 0);
            var transform = new TransformGroup();
            transform.Children.Add(zoom); transform.Children.Add(turn); transform.Children.Add(paperLift);
            Frame.RenderTransform = transform;
            Frame.Cursor = Cursors.SizeAll;
            photo.Stretch = Stretch.Uniform;
            photo.SizeChanged += delegate { photo.Clip = new RectangleGeometry(new Rect(0, 0, photo.ActualWidth, photo.ActualHeight), 7, 7); };
            var layer = new Grid();
            layer.Children.Add(photo);
            hudBadge = new Border { Background = new SolidColorBrush(Color.FromArgb(205, 24, 30, 38)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8), Opacity = 0, IsHitTestVisible = false, Child = hudText };
            layer.Children.Add(hudBadge);
            Frame.Child = layer;
            hudTimer.Tick += delegate { hudTimer.Stop(); hudBadge.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180))); };
            PinButton.Content = pin;
            PinButton.Width = PinButton.Height = 32;
            PinButton.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(LightTheme.Sheet("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='#01FFFFFF'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>"));
            PinButton.HorizontalAlignment = HorizontalAlignment.Center;
            PinButton.VerticalAlignment = VerticalAlignment.Top;
            PinButton.Focusable = false;
            PinButton.Cursor = Cursors.Hand;
            PinButton.Opacity = 0;
            PinButton.RenderTransform = pinLift;
            PinButton.ToolTip = new ToolTip { Content = "挂回晾衣绳", Style = LightTheme.HintStyle,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Right, HorizontalOffset = 4 };
            ToolTipService.SetInitialShowDelay(PinButton, 650);
            System.Windows.Automation.AutomationProperties.SetName(PinButton, "挂回晾衣绳");
            PinButton.Click += delegate { ReturnToRope(); };
            var surface = new Grid();
            surface.Children.Add(Frame); surface.Children.Add(PinButton);
            Content = surface;
            ApplyTheme(theme, colorIndex);
            Frame.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                BringToFront();
                moving = true;
                var cursor = WindowsNative.Cursor();
                moveStart = new Point(cursor.X, cursor.Y);
                anchorStart = anchor;
                LiftPin(true);
                Frame.CaptureMouse();
            };
            Frame.MouseMove += delegate
            {
                if (!moving) return;
                var cursor = WindowsNative.Cursor();
                anchor = anchorStart + (new Point(cursor.X, cursor.Y) - moveStart);
                Position();
            };
            Frame.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true; moving = false; LiftPin(false); Frame.ReleaseMouseCapture(); Position();
            };
            Frame.LostMouseCapture += delegate { if (moving) { moving = false; LiftPin(false); Position(); } };
            Frame.MouseRightButtonUp += ShowPinMenu;
            PreviewMouseWheel += ResizePicture;
            PreviewKeyDown += async delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; ReturnToRope(); }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C && bitmap != null)
                {
                    e.Handled = true;
                    try
                    {
                        var data = new DataObject(); data.SetImage(bitmap); data.SetData(ClipboardRules.OwnFormat, "1");
                        await WindowsClipboard.Write(data);
                    }
                    catch { }
                }
            };
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                WindowsNative.PrepareOverlay(handle);
                HwndSource.FromHwnd(handle).AddHook(delegate(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
                {
                    if (message == 0x21) { handled = true; return new IntPtr(3); }
                    return IntPtr.Zero;
                });
                Position();
            };
            Loaded += delegate { dropStarted = clock.Elapsed.TotalSeconds; StartRendering(); };
            Closing += delegate { hudTimer.Stop(); ReturnBounds = PhotoRect(); };
            Closed += delegate { hudTimer.Stop(); CompositionTarget.Rendering -= Render; };
            DpiChanged += delegate { placedLeft = int.MinValue; Dispatcher.BeginInvoke(new Action(Position)); };
            bitmap = picture;
            photo.Source = bitmap;
            if (stayAtOrigin)
            {
                pictureScale = Math.Min(1, Math.Min(Math.Max(1, origin.Width / dpi) / bitmap.PixelWidth, Math.Max(1, origin.Height / dpi) / bitmap.PixelHeight));
                double exactW = (bitmap.PixelWidth * pictureScale + 38) * dpi;
                double exactH = (bitmap.PixelHeight * pictureScale + 50) * dpi;
                anchor = fallStart = landing = new Point(
                    Math.Max(screen.WorkingArea.Left + exactW / 2, Math.Min(screen.WorkingArea.Right - exactW / 2, origin.X + origin.Width / 2)),
                    Math.Max(screen.WorkingArea.Top + 17 * dpi, Math.Min(screen.WorkingArea.Bottom - exactH + 17 * dpi, origin.Y - 12 * dpi)));
            }
            else
            {
                pictureScale = Math.Min(1, Math.Min(Math.Min(560, screen.WorkingArea.Width / dpi * 0.75) / bitmap.PixelWidth,
                    Math.Min(420, screen.WorkingArea.Height / dpi * 0.75) / bitmap.PixelHeight));
                double landingWidth = (bitmap.PixelWidth * pictureScale + 38) * dpi;
                double landingHeight = (bitmap.PixelHeight * pictureScale + 50) * dpi;
                landing = new Point(
                    Math.Max(screen.WorkingArea.Left + landingWidth / 2, Math.Min(screen.WorkingArea.Right - landingWidth / 2, fallStart.X)),
                    Math.Max(screen.WorkingArea.Top + 17 * dpi, Math.Min(screen.WorkingArea.Bottom - landingHeight + 17 * dpi, fallStart.Y + Math.Max(120 * dpi, screen.WorkingArea.Height * 0.16))));
            }
            Width = bitmap.PixelWidth * pictureScale + 38;
            Height = bitmap.PixelHeight * pictureScale + 50;
            zoom.ScaleX = (startWidth + 14) / (Width - 24);
            zoom.ScaleY = (startHeight + 14) / (Height - 36);
            turn.Angle = initialTilt;
            ReturnBounds = origin;
        }

        public void ApplyTheme(LineTheme theme, int colorIndex)
        {
            pin.Apply(theme, colorIndex);
        }

        void LiftPin(bool lifted)
        {
            pinLift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(lifted ? -4 : 0, TimeSpan.FromSeconds(0.14)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            paperLift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(lifted ? -1 : 0, TimeSpan.FromSeconds(0.14)));
            ((DropShadowEffect)Frame.Effect).BeginAnimation(DropShadowEffect.ShadowDepthProperty, new DoubleAnimation(lifted ? 6 : 4, TimeSpan.FromSeconds(0.14)));
        }

        void ReturnToRope()
        {
            if (returning) return;
            returning = true;
            PinButton.IsEnabled = false;
            ToolTipService.SetIsEnabled(PinButton, false);
            ((ToolTip)PinButton.ToolTip).IsOpen = false;
            pinLift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5, TimeSpan.FromSeconds(0.09)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var fade = new DoubleAnimation(0, TimeSpan.FromSeconds(0.09));
            fade.Completed += delegate { Close(); };
            PinButton.BeginAnimation(OpacityProperty, fade);
        }

        public void UpdateImage()
        {
            bitmap = ReadPicture(Item.Path);
            photo.Source = bitmap;
            if (handle != IntPtr.Zero)
            {
                var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X, (int)anchor.Y));
                double dpi = WindowsNative.MonitorScale(screen);
                pictureScale = Math.Min(pictureScale, Math.Min((screen.WorkingArea.Width / dpi - 40) / bitmap.PixelWidth,
                    (screen.WorkingArea.Height / dpi - 52) / bitmap.PixelHeight));
                StartRendering();
            }
        }

        public static BitmapSource ReadPicture(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var bitmap = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                bitmap.Freeze();
                return bitmap;
            }
        }

        void StartRendering()
        {
            if (rendering) return;
            rendering = true;
            CompositionTarget.Rendering += Render;
            Render(null, EventArgs.Empty);
        }

        void Render(object sender, EventArgs args)
        {
            double now = clock.Elapsed.TotalSeconds;
            double elapsed = Math.Max(0, now - dropStarted);
            double progress = MotionTiming.Progress(elapsed / MotionTiming.PinDrop);
            Width = bitmap.PixelWidth * pictureScale + 38;
            Height = bitmap.PixelHeight * pictureScale + 50;
            zoom.ScaleX = (startWidth + 14) / (Width - 24) * (1 - progress) + progress;
            zoom.ScaleY = (startHeight + 14) / (Height - 36) * (1 - progress) + progress;
            turn.Angle = initialTilt * (1 - progress);
            if (!IsHitTestVisible)
            {
                double settle = MotionTiming.Progress((elapsed - MotionTiming.PinDrop) / MotionTiming.PinSettle);
                double bounce = Math.Sin(Math.PI * settle);
                anchor = fallStart + (landing - fallStart) * progress - new Vector(0, 1.2 * displayScale * bounce * bounce);
                PinButton.Opacity = settle;
                pinLift.Y = -6 * (1 - settle);
                if (elapsed >= MotionTiming.PinDrop + MotionTiming.PinSettle) IsHitTestVisible = true;
            }
            Position();
            if (IsHitTestVisible)
            {
                rendering = false;
                CompositionTarget.Rendering -= Render;
            }
        }

        void Position()
        {
            var screen = IsHitTestVisible ? (moving ? WindowsNative.ScreenAtPointer() : Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X, (int)anchor.Y))) : display;
            double dpi = IsHitTestVisible ? WindowsNative.MonitorScale(screen) : displayScale;
            if (IsHitTestVisible && !moving)
            {
                double maximum = Math.Min((screen.WorkingArea.Width / dpi - 40) / bitmap.PixelWidth, (screen.WorkingArea.Height / dpi - 52) / bitmap.PixelHeight);
                if (pictureScale > maximum) { pictureScale = Math.Max(0.001, maximum); Width = bitmap.PixelWidth * pictureScale + 38; Height = bitmap.PixelHeight * pictureScale + 50; }
            }
            var cache = Frame.CacheMode as BitmapCache; if (cache != null && Math.Abs(cache.RenderAtScale - dpi) > 0.001) cache.RenderAtScale = dpi;
            int width = (int)Math.Round(Width * dpi), height = (int)Math.Round(Height * dpi);
            int left = (int)Math.Round(anchor.X - width / 2.0), top = (int)Math.Round(anchor.Y - 17 * dpi);
            if (IsHitTestVisible && !moving)
            {
                left = Math.Max(screen.WorkingArea.Left, Math.Min(screen.WorkingArea.Right - width, left));
                top = Math.Max(screen.WorkingArea.Top, Math.Min(screen.WorkingArea.Bottom - height, top));
            }
            if (left == placedLeft && top == placedTop && width == placedWidth && height == placedHeight) return;
            bool resize = width != placedWidth || height != placedHeight;
            placedLeft = left; placedTop = top; placedWidth = width; placedHeight = height;
            WindowsNative.SetWindowPos(handle, IntPtr.Zero, left, top, width, height, resize ? 0x14u : 0x15u);
        }

        public void BringToFront()
        {
            if (handle != IntPtr.Zero)
                WindowsNative.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
        }

        void FlashHud(string label)
        {
            hudText.Text = label;
            hudBadge.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(90)));
            hudTimer.Stop(); hudTimer.Start();
        }

        void ShowPinMenu(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BringToFront();
            var menu = new LightMenu("桌面贴图", Math.Round(Opacity * 100) + "% 不透明");
            menu.AddAction("复制图片", "copy", async delegate
            {
                if (bitmap == null) return;
                try
                {
                    var data = new DataObject();
                    data.SetImage(bitmap);
                    data.SetData("PNG", new MemoryStream(ImageContent.EncodeClipboard(bitmap)));
                    data.SetData(ClipboardRules.OwnFormat, "1");
                    await WindowsClipboard.Write(data);
                    FlashHud("已复制");
                }
                catch { }
            });
            bool opensDialog = false;
            if (act != null)
            {
                menu.AddAction("识别文字", "ocr", delegate { opensDialog = true; act(ShotAction.Ocr, Item); });
                menu.AddAction("编辑图片", "edit", delegate { opensDialog = true; act(ShotAction.Edit, Item); });
            }
            menu.Separator();
            if (Opacity < 0.99) menu.AddAction("恢复 100% 不透明", "refresh", delegate { Opacity = 1.0; FlashHud("100%"); });
            menu.AddAction("挂回晾衣绳", "pin", ReturnToRope);
            menu.Footer("滚轮缩放 · Ctrl+滚轮调透明度");
            menu.PlacementTarget = Frame;
            IntPtr previousForeground = WindowsNative.GetForegroundWindow();
            menu.Closed += delegate
            {
                if (!opensDialog && handle != IntPtr.Zero && previousForeground != IntPtr.Zero && previousForeground != handle)
                {
                    IntPtr currentForeground = WindowsNative.GetForegroundWindow();
                    if (currentForeground == handle || WindowsNative.WindowProcess(currentForeground) == WindowsNative.WindowProcess(handle))
                        WindowsNative.SetForegroundWindow(previousForeground);
                }
            };
            if (handle != IntPtr.Zero) WindowsNative.SetForegroundWindow(handle);
            menu.IsOpen = true;
        }

        void ResizePicture(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            BringToFront();
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                double next = Math.Max(0.3, Math.Min(1.0, Math.Round((Opacity + (e.Delta > 0 ? 0.1 : -0.1)) * 10) / 10.0));
                Opacity = next;
                FlashHud(Math.Round(next * 100) + "%");
                return;
            }
            var screen = WindowsNative.ScreenAtPointer();
            double dpi = WindowsNative.MonitorScale(screen);
            double maximum = Math.Min((screen.WorkingArea.Width / dpi - 40) / bitmap.PixelWidth,
                (screen.WorkingArea.Height / dpi - 52) / bitmap.PixelHeight);
            pictureScale = Math.Max(Math.Min(0.08, maximum), Math.Min(maximum, pictureScale * Math.Pow(1.12, e.Delta / 120.0)));
            StartRendering();
        }

        public Rect PhotoRect()
        {
            return new Rect(Frame.PointToScreen(new Point()), Frame.PointToScreen(new Point(Frame.ActualWidth, Frame.ActualHeight)));
        }
    }
}
