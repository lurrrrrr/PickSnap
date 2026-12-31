using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenLine
{
    internal static class PictureBasket
    {
        static readonly Dictionary<string, BitmapSource> pictures = new Dictionary<string, BitmapSource>();
        // 原图中的裁切边界与穿绳支点，保证换皮肤后挂钩仍贴住绳子。
        static readonly Int32Rect[] bounds = {
            new Int32Rect(40, 90, 1170, 1045), new Int32Rect(50, 105, 1150, 1000),
            new Int32Rect(110, 100, 1050, 975), new Int32Rect(20, 115, 1220, 1005),
            new Int32Rect(50, 95, 1160, 1020)
        };
        static readonly Point[] hooks = { new Point(592, 155), new Point(584, 165), new Point(565, 178), new Point(599, 175), new Point(573, 155) };
        static readonly double[] rims = { 735, 710, 740, 710, 700 };

        public static BitmapSource Source(LineTheme theme)
        {
            BitmapSource picture;
            if (pictures.TryGetValue(theme.Id, out picture)) return picture;
            picture = SkinImages.Crop("PickSnap.Basket." + theme.Id, bounds[Array.IndexOf(LineTheme.All, theme)]);
            pictures.Add(theme.Id, picture);
            return picture;
        }

        public static Point Hook(LineTheme theme)
        {
            int index = Array.IndexOf(LineTheme.All, theme);
            return new Point((hooks[index].X - bounds[index].X) * 112 / bounds[index].Width,
                (hooks[index].Y - bounds[index].Y) * 112 / bounds[index].Width);
        }

        public static Point Mouth(LineTheme theme)
        {
            int index = Array.IndexOf(LineTheme.All, theme);
            return new Point(56, (rims[index] - bounds[index].Y) * 112 / bounds[index].Width);
        }
    }

    internal sealed class BasketWindow : Window
    {
        static readonly ControlTemplate choiceTemplate = (ControlTemplate)XamlReader.Parse(LightTheme.Sheet(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
          <Border x:Name='Surface' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='10'><ContentPresenter HorizontalAlignment='Stretch'/></Border>
        </ControlTemplate>"));
        static readonly Style choiceFocusStyle = (Style)XamlReader.Parse(LightTheme.Sheet(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Control'>
          <Setter Property='Template'><Setter.Value><ControlTemplate><Border BorderBrush='#6B94CA' BorderThickness='1.5' CornerRadius='10' Margin='-1'/></ControlTemplate></Setter.Value></Setter>
        </Style>"));
        readonly Gallery gallery;

        readonly Action<CaptureItem> hang;
        readonly Action<ShotAction, CaptureItem> act;
        readonly HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // 当前框选手势造成的选中：矩形变动时据此实时反选，手势结束即清空。
        readonly HashSet<string> bandTouched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly UniformGrid thumbnails = new UniformGrid { Columns = 3, VerticalAlignment = VerticalAlignment.Top };
        readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Tag = "nodrag", Cursor = Cursors.Arrow };
        readonly TextBlock empty = new TextBlock { TextAlignment = TextAlignment.Center, Foreground = LightTheme.Brush("#65717F"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock status = new TextBlock { FontSize = 14, Foreground = LightTheme.Brush("#283343"), VerticalAlignment = VerticalAlignment.Center };
        readonly Image preview = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(18, 10, 18, 12) };
        readonly TextBlock previewHint = new TextBlock { Text = "选择图片，查看大图", FontSize = 14, Foreground = LightTheme.Brush("#65717F"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock metadata = new TextBlock { FontSize = 12, Foreground = LightTheme.Brush("#65717F"), Margin = new Thickness(16, 0, 16, 14) };
        // 常驻数量摘要：绳上 = 当前挂在绳子上的张数（最多 24 张，可横向滚动看完），
        // 贴图 = 已钉到桌面，待挂 = 收集了但不在绳上（绳子挂满后最早的会自动退回到这里）。
        // 顶部数量摘要：一枚一枚的彩色圆角小胶囊，每项独立、间距拉开，口径一眼可分。
        readonly StackPanel summary = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Dictionary<string, Button> choices = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Action> updaters = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        List<string> ordered = new List<string>();
        string lastClicked;
        readonly Dictionary<CaptureItem, Image> pictures = new Dictionary<CaptureItem, Image>();
        readonly HashSet<Image> visiblePictures = new HashSet<Image>();
        readonly HashSet<Image> loadingPictures = new HashSet<Image>();
        static readonly SemaphoreSlim thumbnailSlots = new SemaphoreSlim(2, 2);
        static readonly SemaphoreSlim previewSlot = new SemaphoreSlim(1, 1);
        internal readonly Button PendingTab, AllTab, HangButton, DeleteButton;
        internal readonly CheckBox SelectAllBox;
        internal readonly CheckBox AutoPurgeSwitch;
        bool selectionSync;
        bool refreshQueued;
        readonly Grid browserContent = new Grid();
        Border previewPane;
        readonly Dictionary<CaptureItem, ImageContent> displayedImages = new Dictionary<CaptureItem, ImageContent>();
        readonly Func<string, bool> isPinned;
        readonly Func<int> ropeRoom;
        readonly Func<int> ropeCapacity;
        bool pendingOnly = true, mounting, closed;
        CaptureItem previewItem;
        ImageContent previewContent;
        int previewVersion;
        // 缩略图高度固定：行距与分布不随图片多少变化，视觉与三排三列时一致。
        const double thumbnailHeight = 140;
        internal int SelectedCount { get { return selected.Count; } }
        internal Image Preview { get { return preview; } }
        internal int VisibleCount { get { return choices.Count; } }
        internal Button ChoiceFor(string path) { return choices[path]; }
        bool visitingFolder;
        Window basketOwner;

        void RestoreAfterFolder()
        {
            if (!visitingFolder) return;
            visitingFolder = false;
            if (basketOwner != null && basketOwner.IsVisible) Owner = basketOwner;
            basketOwner = null;
            Topmost = true;
        }

        public BasketWindow(Gallery gallery, Action<CaptureItem> hang, Action<ShotAction, CaptureItem> act, Func<string, bool> isPinned = null, Func<int> ropeRoom = null, Func<int> ropeCapacity = null, Action<bool> setAutoPurge = null)
        {
            this.gallery = gallery; this.hang = hang; this.act = act; this.isPinned = isPinned; this.ropeRoom = ropeRoom; this.ropeCapacity = ropeCapacity;
            Title = "图片篮子 · PickSnap";
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true;
            FontFamily = LightTheme.UiFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            AutomationProperties.SetAutomationId(this, "PictureBasket");
            var screen = WindowsNative.ScreenAtPointer();
            double dpi = WindowsNative.MonitorScale(screen);
            Width = Math.Min(1040, screen.WorkingArea.Width / dpi - 32);
            // 窗口顶边要落在绳子（顶部 220 DIP 的置顶横带）下方：贴太近时标题栏会被绳子压住，
            // 鼠标都被绳子接走，整窗看起来像"钉死"。屏幕矮时优先压缩高度，保证底部不越界。
            double room = screen.WorkingArea.Height / dpi - 252;
            Height = screen.WorkingArea.Height / dpi < 650 ? Math.Max(220, screen.WorkingArea.Height / dpi - 32) : Math.Min(660, Math.Max(380, room));
            MinWidth = Math.Min(720, Width); MinHeight = Math.Min(420, Height);

            var body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 48 });
            body.RowDefinitions.Add(new RowDefinition());
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(68) });
            var card = LightTheme.Card(body); card.Padding = new Thickness(0); Content = card;
            body.SizeChanged += delegate { body.Clip = new RectangleGeometry(new Rect(0, 0, body.ActualWidth, body.ActualHeight), 13, 13); };

            // 面板本身也是拖放目标：绳子上的图片不必瞄准右端的小图标，
            // 直接拖进打开着的篮子窗口就能收下（与拖到篮子图标等效，松手只取第一张）。
            AllowDrop = true;
            DragOver += delegate(object sender, DragEventArgs e)
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                bool match = paths != null && paths.Any(path => gallery.Contains(path));
                e.Effects = match ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
                card.BorderBrush = LightTheme.Brush(match ? "#3B6EB5" : "#E0E4EA");
            };
            DragLeave += delegate { card.BorderBrush = LightTheme.Brush("#E0E4EA"); };
            Drop += delegate(object sender, DragEventArgs e)
            {
                card.BorderBrush = LightTheme.Brush("#E0E4EA");
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null)
                    foreach (string path in paths)
                    {
                        var item = gallery.Collected.FirstOrDefault(image => FileRules.SameFile(image.Path, path));
                        if (item != null && gallery.Contains(path)) { act(ShotAction.Remove, item); break; }
                    }
                e.Handled = true;
            };

            var heading = new Grid { Margin = new Thickness(24, 0, 20, 0) };
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = "图片篮子", FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = LightTheme.Brush("#283343"), VerticalAlignment = VerticalAlignment.Center });
            heading.Children.Add(title);
            var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var openFolder = LightTheme.Button("", delegate
            {
                // 暂时退出绳子的置顶窗口组，让资源管理器位于篮子前方。
                visitingFolder = true;
                basketOwner = Owner;
                Owner = null;
                Topmost = false;
                try { WindowsShell.OpenInbox(gallery.Store); }
                catch (Exception error)
                {
                    gallery.Store.Log(error);
                    RestoreAfterFolder(); Activate();
                    MessageBox.Show(this, "无法打开图片文件夹，请重试。", "PickSnap");
                }
            }, "quiet");
            openFolder.Content = LightTheme.Icon("folder", 17);
            openFolder.Width = openFolder.Height = 28; openFolder.MinWidth = 0; openFolder.Padding = new Thickness(0);
            openFolder.Margin = new Thickness(0, 0, 12, 0); openFolder.ToolTip = "打开图片保存文件夹";
            AutomationProperties.SetName(openFolder, "打开图片保存文件夹");
            tools.Children.Add(openFolder);
            tools.Children.Add(new Border { Width = 1, Height = 16, Background = LightTheme.Brush("#E0E4EA"), VerticalAlignment = VerticalAlignment.Center });
            tools.Children.Add(new TextBlock { Text = "自动清理 7 天前的旧图", FontSize = 12, Foreground = LightTheme.Brush("#65717F"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) });
            AutoPurgeSwitch = new SwitchBox { Style = LightTheme.SwitchStyle, IsChecked = gallery.Store.State.AutoPurge, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(AutoPurgeSwitch, "自动清理 7 天前的旧图");
            AutoPurgeSwitch.ToolTip = "超过 7 天未修改的图片会移入回收站";
            AutoPurgeSwitch.Click += delegate
            {
                try { if (setAutoPurge != null) setAutoPurge(AutoPurgeSwitch.IsChecked == true); }
                catch (Exception error) { gallery.Store.Log(error); MessageBox.Show("清理设置未保存，请重试。", "PickSnap"); }
                AutoPurgeSwitch.IsChecked = gallery.Store.State.AutoPurge;
            };
            tools.Children.Add(AutoPurgeSwitch);
            var close = LightTheme.Button("", Close, "quiet"); close.Content = LightTheme.CloseIcon();
            close.Width = close.Height = 28; close.MinWidth = 0; close.Padding = new Thickness(0); close.Margin = new Thickness(20, 0, 0, 0);
            AutomationProperties.SetName(close, "关闭图片篮子"); tools.Children.Add(close); Grid.SetColumn(tools, 1); heading.Children.Add(tools);
            body.Children.Add(new Border { BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(0, 0, 0, 1), Child = heading });

            var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            PendingTab = LightTheme.Button("待挂", delegate { pendingOnly = true; Refresh(); });
            AllTab = LightTheme.Button("全部", delegate { pendingOnly = false; Refresh(); });
            PendingTab.Margin = new Thickness(0, 0, 8, 0); tabs.Children.Add(PendingTab); tabs.Children.Add(AllTab);
            var tabRow = new Grid { Margin = new Thickness(24, 8, 24, 8) };
            tabRow.ColumnDefinitions.Add(new ColumnDefinition()); tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tabRow.Children.Add(tabs);
            summary.HorizontalAlignment = HorizontalAlignment.Right;
            summary.ToolTip = "绳上：已挂数量 / 容量；贴图：桌面上的图片；待挂：尚未挂上的图片";
            Grid.SetColumn(summary, 1); tabRow.Children.Add(summary);
            var tabBar = new Border { BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(0, 0, 0, 1), Child = tabRow };
            Grid.SetRow(tabBar, 1); body.Children.Add(tabBar);

            var content = browserContent; content.ClipToBounds = true;
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            var left = new Grid { Margin = new Thickness(14, 12, 10, 10), ClipToBounds = true };
            scroll.Content = thumbnails; left.Children.Add(scroll); left.Children.Add(empty);
            LightTheme.KeepScrollSteadyOnClick(scroll, thumbnails);
            // Ctrl+左键：按下未拖动 = 普通点击（按钮自己弹 Click，Ctrl+点击切换选中不受影响）；
            // 拖动超过 3px 才算框选——捕获鼠标、拉虚线矩形，框到的图批量加入选中（保留已有选中，可多次框选）。
            // 拖到列表上下边缘 28px 内时自动滚动，长列表一次框不完也能连续框。
            var bandLayer = new Canvas { IsHitTestVisible = false };
            var band = new System.Windows.Shapes.Rectangle
            {
                Stroke = LightTheme.Brush("#3B6EB5"), StrokeThickness = 1.2,
                StrokeDashArray = new DoubleCollection { 4, 2.5 }, StrokeDashCap = PenLineCap.Round,
                Fill = LightTheme.Brush("#122463AE"), RadiusX = 3, RadiusY = 3, Visibility = Visibility.Collapsed
            };
            bandLayer.Children.Add(band); left.Children.Add(bandLayer);
            Point? bandStart = null; bool bandActive = false;
            var bandScroll = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            bandScroll.Tick += delegate
            {
                if (!bandActive || bandStart == null) { bandScroll.Stop(); return; }
                Rect view = scroll.TransformToAncestor(left).TransformBounds(new Rect(scroll.RenderSize));
                Point cursor = Mouse.GetPosition(left);
                double speed = cursor.Y < view.Top + 28 ? -14 : cursor.Y > view.Bottom - 28 ? 14 : 0;
                if (speed != 0)
                {
                    scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset + speed)));
                    BandSweep(band, bandStart.Value, Mouse.GetPosition(thumbnails), left, UpdateSelection);
                }
            };
            left.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || e.OriginalSource is System.Windows.Controls.Primitives.ScrollBar) return;
                bandStart = e.GetPosition(thumbnails); bandActive = false; // 起点记内容坐标：滚动后仍锚在最初那块上。
            };
            left.PreviewMouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (bandStart == null) return;
                Point now = e.GetPosition(thumbnails);
                if (!bandActive && (Math.Abs(now.X - bandStart.Value.X) > 3 || Math.Abs(now.Y - bandStart.Value.Y) > 3))
                {
                    bandActive = true; band.Visibility = Visibility.Visible;
                    bandTouched.Clear(); // 新手势从头计：之前手势的选中不再回退。
                    left.CaptureMouse(); bandScroll.Start();
                }
                if (!bandActive) return;
                e.Handled = true;
                BandSweep(band, bandStart.Value, now, left, UpdateSelection);
            };
            // 框选进行中接管滚轮：内容滚动、矩形起点随内容锚定，命中按新位置实时重算。
            // 平时（未框选）不加 Handled，滚轮照常交给 ScrollViewer。
            left.PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                if (!bandActive || bandStart == null) return;
                scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset - e.Delta)));
                BandSweep(band, bandStart.Value, Mouse.GetPosition(thumbnails), left, UpdateSelection);
                e.Handled = true;
            };
            left.PreviewMouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (bandStart == null) return;
                bool wasBand = bandActive;
                bandStart = null; bandActive = false; band.Visibility = Visibility.Collapsed; bandScroll.Stop();
                bandTouched.Clear(); // 手势结束，记录清空；已确定的选中保留。
                if (left.IsMouseCaptured) left.ReleaseMouseCapture();
                if (wasBand) e.Handled = true; // 框选结束吞掉释放事件，避免落到缩略图上误触发单击。
                // 未拖动的 Ctrl+单击什么都不做——Click 已由按钮正常发出。
            };
            left.LostMouseCapture += delegate
            {
                if (!bandActive && bandStart == null) return;
                bandStart = null; bandActive = false; band.Visibility = Visibility.Collapsed; bandScroll.Stop(); bandTouched.Clear();
            };
            Closed += delegate { bandScroll.Stop(); };
            var leftHost = new Border { Background = LightTheme.Brush("#F4F5F7"), Child = left };
            content.Children.Add(leftHost);
            scroll.ScrollChanged += delegate { UpdateThumbnails(); };
            Loaded += delegate { UpdateThumbnails(); if (previewItem != null) ShowPreview(previewItem); };
            var previewBody = new Grid { ClipToBounds = true };
            previewBody.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            previewBody.RowDefinitions.Add(new RowDefinition());
            previewBody.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            previewBody.Children.Add(new TextBlock { Text = "预览", Margin = new Thickness(16, 10, 0, 0), FontSize = 12, FontWeight = FontWeights.Medium, Foreground = LightTheme.Brush("#667085") });
            Grid.SetRow(preview, 1); previewBody.Children.Add(preview);
            Grid.SetRow(previewHint, 1); previewBody.Children.Add(previewHint);
            Grid.SetRow(metadata, 2); previewBody.Children.Add(metadata);
            previewBody.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { if (e.ClickCount == 2 && previewItem != null) act(ShotAction.Open, previewItem); };
            previewBody.ToolTip = "双击打开原图";
            var previewPanel = new Border { Background = LightTheme.Brush("#FFFFFF"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(14, 12, 18, 12), Child = previewBody };
            var right = new Border { Background = LightTheme.Brush("#F4F5F7"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(1, 0, 0, 0), Child = previewPanel };
            previewPane = right; Grid.SetColumn(right, 1); content.Children.Add(right);
            Grid.SetRow(content, 2); body.Children.Add(content);

            var footer = new Grid { Margin = new Thickness(24, 0, 36, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            SelectAllBox = new CheckBox { Content = "全选", Style = LightTheme.SelectionStyle, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            System.Windows.Automation.AutomationProperties.SetName(SelectAllBox, "选择全部图片");
            SelectAllBox.Click += delegate { if (!selectionSync) SelectAll(); }; footer.Children.Add(SelectAllBox);
            status.TextTrimming = TextTrimming.CharacterEllipsis; status.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(status, 1); footer.Children.Add(status);
            DeleteButton = LightTheme.Button("删除所选", DeleteSelected, "danger");
            DeleteButton.MinWidth = 112; DeleteButton.Height = 36;
            DeleteButton.HorizontalAlignment = HorizontalAlignment.Right; DeleteButton.VerticalAlignment = VerticalAlignment.Center;
            DeleteButton.Margin = new Thickness(0, 0, 12, 0);
            DeleteButton.ToolTip = "收集副本移到回收站，外部原图只移除记录";
            AutomationProperties.SetName(DeleteButton, "删除所选图片"); Grid.SetColumn(DeleteButton, 2); footer.Children.Add(DeleteButton);
            HangButton = LightTheme.Button("挂上绳子", Mount, "primary"); HangButton.MinWidth = 112; HangButton.Height = 36;
            HangButton.HorizontalAlignment = HorizontalAlignment.Right; HangButton.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(HangButton, "挂上绳子"); Grid.SetColumn(HangButton, 3); footer.Children.Add(HangButton);
            foreach (var button in new[] { PendingTab, AllTab, DeleteButton, HangButton })
            {
                button.FontWeight = FontWeights.Normal;
            }
            foreach (var button in new[] { DeleteButton, HangButton }) button.FontSize = 14;
            var bottom = new Border { Background = LightTheme.Brush("#F9FAFC"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
            Grid.SetRow(bottom, 3); body.Children.Add(bottom);
            // 右下角缩放手柄：无边框窗口没有系统边框可拖，想放大看图就只能靠这个角。
            var grip = new Border
            {
                Width = 26, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.SizeNWSE,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = "拖动调整窗口大小"
            };
            grip.Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M9,21 L21,9 M15,21 L21,15"),
                Stroke = LightTheme.Brush("#C3CCD8"), StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 5, 5)
            };
            bool resizing = false;
            double resizeFromX = 0, resizeFromY = 0, resizeStartWidth = 0, resizeStartHeight = 0;
            double maxWidth = screen.WorkingArea.Width / dpi - 16, maxHeight = screen.WorkingArea.Height / dpi - 16;
            // 尺寸按渲染帧应用：高报告率鼠标一秒能送来上千条移动消息，每条都改 Width/Height
            // 会把整窗布局压垮（表现为拖拽缩放一顿一顿）。先把目标记下来，每帧最多布局一次。
            double pendingWidth = 0, pendingHeight = 0;
            bool resizeScheduled = false;
            EventHandler applyResize = null;
            applyResize = delegate
            {
                CompositionTarget.Rendering -= applyResize;
                resizeScheduled = false;
                if (resizing) { Width = pendingWidth; Height = pendingHeight; }
            };
            grip.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                var from = WindowsNative.Cursor();
                resizing = true; resizeFromX = from.X; resizeFromY = from.Y;
                resizeStartWidth = Width; resizeStartHeight = Height;
                pendingWidth = resizeStartWidth; pendingHeight = resizeStartHeight;
                grip.CaptureMouse(); e.Handled = true;
            };
            grip.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (!resizing) return;
                var now = WindowsNative.Cursor();
                pendingWidth = Math.Max(MinWidth, Math.Min(maxWidth, resizeStartWidth + (now.X - resizeFromX) / dpi));
                pendingHeight = Math.Max(MinHeight, Math.Min(maxHeight, resizeStartHeight + (now.Y - resizeFromY) / dpi));
                if (resizeScheduled) return;
                resizeScheduled = true;
                CompositionTarget.Rendering += applyResize;
            };
            grip.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (!resizing) return;
                if (resizeScheduled) { CompositionTarget.Rendering -= applyResize; resizeScheduled = false; }
                resizing = false;
                Width = pendingWidth; Height = pendingHeight;
                grip.ReleaseMouseCapture(); e.Handled = true;
            };
            Grid.SetRow(grip, 3); body.Children.Add(grip);
            SourceInitialized += delegate
            {
                var handle = new WindowInteropHelper(this).Handle;
                int width = (int)Math.Round(Width * dpi), height = (int)Math.Round(Height * dpi);
                int gap = (int)Math.Round(16 * dpi), ropeBottom = (int)Math.Round(220 * dpi);
                // 顶边尽量落在绳子下方 16px；屏幕不够高时上移，但不能进入绳子那一条。
                int top = screen.WorkingArea.Top + Math.Min(ropeBottom + gap,
                    Math.Max(gap, screen.WorkingArea.Height - height - gap));
                // HWND_TOPMOST 显式放到置顶组最前：绳子窗口也是置顶的，只 Show 不改 z 序时
                // 篮子可能被绳子压住——能看见，但点哪里都被绳子接走，只有露在外面的「×」有反应。
                WindowsNative.SetWindowPos(handle, new IntPtr(-1),
                    screen.WorkingArea.Left + (screen.WorkingArea.Width - width) / 2, top, width, height, 0x10);
            };
            bool fittingDisplay = false;
            Action fitDisplay = delegate
            {
                if (closed || fittingDisplay) return;
                var handle = new WindowInteropHelper(this).Handle;
                WindowsNative.Rectangle bounds;
                if (handle == IntPtr.Zero || !WindowsNative.GetWindowRect(handle, out bounds)) return;
                fittingDisplay = true;
                try
                {
                    screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2));
                    dpi = WindowsNative.MonitorScale(screen);
                    maxWidth = Math.Max(1, screen.WorkingArea.Width / dpi - 16); maxHeight = Math.Max(1, screen.WorkingArea.Height / dpi - 16);
                    MinWidth = Math.Min(720, maxWidth); MinHeight = Math.Min(420, maxHeight);
                    Width = Math.Min(Width, maxWidth); Height = Math.Min(Height, maxHeight);
                    int width = (int)Math.Round(Width * dpi), height = (int)Math.Round(Height * dpi);
                    int x = Math.Max(screen.WorkingArea.Left, Math.Min(screen.WorkingArea.Right - width, bounds.Left));
                    int y = Math.Max(screen.WorkingArea.Top, Math.Min(screen.WorkingArea.Bottom - height, bounds.Top));
                    WindowsNative.SetWindowPos(handle, IntPtr.Zero, x, y, width, height, 0x14);
                }
                finally { fittingDisplay = false; }
            };
            DpiChanged += delegate { Dispatcher.BeginInvoke(fitDisplay, System.Windows.Threading.DispatcherPriority.Loaded); };
            LocationChanged += delegate
            {
                if (fittingDisplay) return;
                var handle = new WindowInteropHelper(this).Handle; WindowsNative.Rectangle bounds;
                if (handle == IntPtr.Zero || !WindowsNative.GetWindowRect(handle, out bounds)) return;
                var current = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2));
                if (current.DeviceName != screen.DeviceName) fitDisplay();
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase && e.Key != Key.Escape) return;
                // 兼容 Windows 习惯：Ctrl+A 全选/取消全选。
                if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    SelectAll(); e.Handled = true; return;
                }
                // 选中之后不用去摸底部按钮：Delete 删除、Enter 挂上绳子。
                if (e.Key == Key.Delete && selected.Count > 0) { DeleteSelected(); e.Handled = true; return; }
                if (e.Key == Key.Enter && selected.Count > 0 && !(Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase)) { Mount(); e.Handled = true; return; }
                if (e.Key == Key.Escape) Close();
            };
            // 拖动区不再只有标题那一条：整块面板上凡是"没有交互含义"的地方都能拖走——
            // 标题、标签行两侧、预览区、按钮之间的缝隙、四周的留白都算。
            // 两种情况例外：缩略图区（那片空白要用来框选），以及按钮/开关/滚动条（它们自己吃左键）。
            // 另外只有真的拖起来（超过 4px）才移动窗口，单击、双击打开原图都不受影响。
            Point? dragFrom = null;
            MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (Draggable(e.OriginalSource)) dragFrom = e.GetPosition(this);
            };
            MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    dragFrom = null;
                    // 悬停光标即提示：四向箭头的地方能拖着窗口走，普通箭头的地方是内容区。
                    Cursor = Draggable(e.OriginalSource) ? Cursors.SizeAll : null;
                    return;
                }
                if (dragFrom == null) return;
                Point now = e.GetPosition(this);
                if (Math.Abs(now.X - dragFrom.Value.X) < 4 && Math.Abs(now.Y - dragFrom.Value.Y) < 4) return;
                dragFrom = null;
                try { DragMove(); }
                catch (InvalidOperationException) { }
            };
            MouseLeftButtonUp += delegate { dragFrom = null; };
            Activated += delegate { if (visitingFolder) RestoreAfterFolder(); };
            // 点面板以外的地方（别的程序、桌面）就收起，不用非去找右上角的 ×。
            Deactivated += delegate
            {
                var settle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
                settle.Tick += delegate
                {
                    settle.Stop();
                    if (closed || IsActive || !IsVisible || visitingFolder) return;
                    // 左键还按着：多半是从绳子往面板里拖图，拖放期间窗口会短暂失活，不能关。
                    if ((WindowsNative.GetAsyncKeyState(0x01) & 0x8000) != 0) return;
                    Point origin = PointToScreen(new Point(0, 0));
                    Point corner = PointToScreen(new Point(ActualWidth, ActualHeight));
                    var cursor = WindowsNative.Cursor();
                    if (cursor.X >= origin.X && cursor.X <= corner.X && cursor.Y >= origin.Y && cursor.Y <= corner.Y) return;
                    Close();
                };
                settle.Start();
            };
            gallery.Changed += GalleryChanged;
            Closed += delegate { closed = true; gallery.Changed -= GalleryChanged; previewVersion++; preview.Source = null; foreach (var image in pictures.Values) image.Source = null; pictures.Clear(); visiblePictures.Clear(); };
            pendingOnly = gallery.Collected.Any(item => !gallery.Contains(item.Path));
            Refresh();
        }

        // 绳子重新排布后会把自己提到置顶组最前，篮子要跟着提回来，
        // 否则又会被压在绳子下面：看得见、点不动。
        internal void BringToFront()
        {
            if (visitingFolder) return;
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
                WindowsNative.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }

        // 面板上"可以拖着走"的地方：祖先链上没有按钮、开关、滚动条，也不在缩略图区
        // 或预览区（Tag='nodrag'）里，都算拖动区；四周留白、标签行两侧、按钮缝隙都包含在内。
        bool Draggable(object source)
        {
            var node = source as DependencyObject;
            while (node != null && node != this)
            {
                if (node is ButtonBase || node is ScrollBar || node is TextBoxBase) return false;
                var element = node as FrameworkElement;
                if (element != null && "nodrag".Equals(element.Tag as string, StringComparison.Ordinal)) return false;
                node = node is Visual || node is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }
            return true;
        }

        void GalleryChanged()
        {
            if (mounting || closed || refreshQueued) return;
            refreshQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate { refreshQueued = false; if (!closed) Refresh(); }), System.Windows.Threading.DispatcherPriority.Background);
        }

        static Border CountPill(string title, object count, string background, string foreground)
        {
            return new Border { Background = LightTheme.Brush(background), CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0),
                Child = new TextBlock { Text = title + " " + count, FontSize = 12, Foreground = LightTheme.Brush(foreground) } };
        }

        internal void RefreshCapacity() { if (!closed) Refresh(); }

        void Refresh()
        {
            AutoPurgeSwitch.IsChecked = gallery.Store.State.AutoPurge;
            selected.RemoveWhere(path => (pendingOnly && gallery.Contains(path)) || !gallery.Collected.Any(i => FileRules.SameFile(i.Path, path)));
            int pending = gallery.Collected.Count(i => !gallery.Contains(i.Path));
            // 数量口径与绳上一致：「已挂上」只统计肉眼可见的夹子；贴到桌面的单独归入「贴图」。
            int pinnedCount = isPinned == null ? 0 : gallery.Collected.Count(i => gallery.Contains(i.Path) && isPinned(i.Path));
            int onRope = gallery.Collected.Count(i => gallery.Contains(i.Path)) - pinnedCount;
            int capacity = ropeCapacity == null ? 0 : ropeCapacity();
            int room = ropeRoom == null ? -1 : Math.Max(0, ropeRoom());
            // 摘要胶囊：一项一枚、颜色分域（绳上蓝、贴图灰、待挂琥珀、状态红/绿），间距拉开方便区分。
            summary.Children.Clear();
            summary.Children.Add(CountPill("绳上", capacity > 0 ? onRope + "/" + capacity : onRope.ToString(), "#E4EEFB", "#1E549B"));
            summary.Children.Add(CountPill("贴图", pinnedCount, "#EDF0F4", "#5B6B7C"));
            summary.Children.Add(CountPill("待挂", pending, "#FCF3E2", "#8A6D35"));
            PendingTab.Content = "待挂 " + pending; AllTab.Content = "全部 " + gallery.Collected.Count;
            PendingTab.Tag = pendingOnly ? "primary" : "quiet"; AllTab.Tag = !pendingOnly ? "primary" : "quiet";
            double offset = scroll.VerticalOffset;
            var items = gallery.Collected.Where(i => !pendingOnly || !gallery.Contains(i.Path)).OrderByDescending(i => i.Written).ThenBy(i => i.Path, StringComparer.OrdinalIgnoreCase).ToArray();
            var byPath = items.ToDictionary(i => i.Path, StringComparer.OrdinalIgnoreCase);
            foreach (string path in choices.Keys.Where(p => !byPath.ContainsKey(p) || !ReferenceEquals(choices[p].DataContext, byPath[p])).ToArray())
            {
                thumbnails.Children.Remove(choices[path]); choices.Remove(path); updaters.Remove(path);
                foreach (var old in pictures.Keys.Where(i => FileRules.SameFile(i.Path, path)).ToArray()) { visiblePictures.Remove(pictures[old]); pictures.Remove(old); displayedImages.Remove(old); }
            }
            ordered = items.Select(i => i.Path).ToList();
            if (lastClicked != null && !ordered.Contains(lastClicked)) lastClicked = null;
            for (int index = 0; index < items.Length; index++)
            {
                var item = items[index];
                if (!choices.ContainsKey(item.Path)) AddChoice(item);
                var choice = choices[item.Path];
                if (thumbnails.Children.IndexOf(choice) != index) { thumbnails.Children.Remove(choice); thumbnails.Children.Insert(index, choice); }
                ImageContent shown;
                if (displayedImages.TryGetValue(item, out shown) && shown != item.Image) pictures[item].Source = null;
                displayedImages[item] = item.Image;
                updaters[item.Path]();
            }
            selected.RemoveWhere(p => !byPath.ContainsKey(p));
            Dispatcher.BeginInvoke(new Action(UpdateThumbnails), System.Windows.Threading.DispatcherPriority.Loaded);
            empty.Text = gallery.Collected.Count == 0 ? "图片篮子还是空的\n截图收集后会出现在这里" : "图片都挂好了\n切换到「全部」查看收集的图片";
            empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            scroll.Visibility = items.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            previewPane.Visibility = items.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            browserContent.ColumnDefinitions[1].Width = items.Length == 0 ? new GridLength(0) : new GridLength(2, GridUnitType.Star);
            scroll.ScrollToVerticalOffset(offset);
            UpdateSelection();
            if (previewItem != null && !items.Contains(previewItem)) previewItem = null;
            if (previewItem == null) ShowPreview(items.FirstOrDefault());
            else if (previewContent != previewItem.Image) ShowPreview(previewItem);
        }

        // 框选一步：起点/当前位置都是**内容坐标**（随滚动移动），所以滚轮翻页后矩形仍锚定在最初选中的那块上。
        // 绘制时换算回可视区坐标；命中判定在内容坐标里做，两边随内容同步滚动，结果稳定。
        void BandSweep(System.Windows.Shapes.Rectangle band, Point start, Point now, Grid left, Action after)
        {
            Rect rect = new Rect(start, now);
            Rect view = thumbnails.TransformToAncestor(left).TransformBounds(rect);
            Canvas.SetLeft(band, view.Left); Canvas.SetTop(band, view.Top); band.Width = view.Width; band.Height = view.Height;
            var inside = new HashSet<string>();
            foreach (var entry in choices)
            {
                if (!ordered.Contains(entry.Key)) continue;
                Rect bounds = entry.Value.TransformToAncestor(thumbnails).TransformBounds(new Rect(0, 0, entry.Value.ActualWidth, entry.Value.ActualHeight));
                if (rect.IntersectsWith(bounds)) inside.Add(entry.Key);
            }
            foreach (string path in bandTouched)
                if (!inside.Contains(path)) selected.Remove(path);
            foreach (string path in inside)
            {
                selected.Add(path);
                bandTouched.Add(path);
            }
            foreach (var update in updaters.Values) update();
            after();
        }

        void AddChoice(CaptureItem item)
        {
            bool mounted = gallery.Contains(item.Path);
            bool pinned = mounted && isPinned != null && isPinned(item.Path); // 已贴到桌面，暂不在绳上
            var stack = new StackPanel();
            var image = new Grid { Height = thumbnailHeight };
            var picture = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(7) }; pictures[item] = picture;
            image.Children.Add(picture);
            // 左上角：状态徽标（已挂上/贴图中/待挂），独立表达图片状态，不与选中状态混叠。
            var stateBadge = new Border { Height = 20, Padding = new Thickness(7, 0, 7, 0), CornerRadius = new CornerRadius(10),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(7) };
            var stateText = new TextBlock { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stateBadge.Child = stateText;
            image.Children.Add(stateBadge);
            // 右上角：选中勾选圆圈，只表达是否被选中，样式在所有卡片上完全一致。
            var mark = new Border { Width = 21, Height = 21, CornerRadius = new CornerRadius(11),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(7),
                BorderThickness = new Thickness(1) };
            mark.Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0,3.5 L3,6.5 L9,0.5"),
                Width = 9.5, Height = 7, Stroke = Brushes.White, StrokeThickness = 1.75,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            image.Children.Add(mark);
            var frame = new Border { Child = image, Background = LightTheme.Brush("#F4F5F7"), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(7) };
            stack.Children.Add(frame);
            var filename = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12, Foreground = LightTheme.Brush("#1F2937"), Margin = new Thickness(3, 7, 3, 0) }; stack.Children.Add(filename);
            stack.Children.Add(new TextBlock { Text = TimeLabel(item.Written), FontSize = 11, Foreground = LightTheme.Brush("#8A96A6"), Margin = new Thickness(3, 3, 3, 0) });
            var cardShell = new Border { Background = LightTheme.Brush("#FFFFFF"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 7, 7, 8), Child = stack };
            var button = new Button { Style = LightTheme.ButtonStyle, Tag = "quiet", VerticalAlignment = VerticalAlignment.Top };
            string previousVisualState = null;
            bool isHovered = false;
            Action applyCardSurface = delegate
            {
                bool chosen = selected.Contains(item.Path);
                cardShell.Background = LightTheme.Brush(chosen ? "#F2F6FC" : (isHovered ? "#FAFBFC" : "#FFFFFF"));
                cardShell.BorderBrush = LightTheme.Brush(chosen ? "#3B6EB5" : (isHovered ? "#D0D6E0" : "#E6E8EE"));
                cardShell.BorderThickness = new Thickness(1);
            };
            Action updateChoice = delegate
            {
                mounted = gallery.Contains(item.Path); pinned = mounted && isPinned != null && isPinned(item.Path);
                bool chosen = selected.Contains(item.Path);
                string key = chosen + "|" + mounted + "|" + pinned + "|" + pendingOnly;
                if (key == previousVisualState) return; previousVisualState = key;
                filename.Text = Path.GetFileName(item.Path);
                applyCardSurface();
                mark.Visibility = chosen ? Visibility.Visible : Visibility.Collapsed;
                mark.Background = LightTheme.Brush("#3B6EB5"); mark.BorderBrush = LightTheme.Brush("#3B6EB5");
                if (mounted)
                {
                    stateBadge.Visibility = Visibility.Visible;
                    stateBadge.Background = LightTheme.Brush("#E4F2E8");
                    stateText.Text = pinned ? "贴图中" : "已挂上";
                    stateText.Foreground = LightTheme.Brush("#2E7D46");
                }
                else if (!pendingOnly)
                {
                    stateBadge.Visibility = Visibility.Visible;
                    stateBadge.Background = LightTheme.Brush("#FCF3E2");
                    stateText.Text = "待挂";
                    stateText.Foreground = LightTheme.Brush("#8A6D35");
                }
                else
                {
                    stateBadge.Visibility = Visibility.Collapsed;
                }
                AutomationProperties.SetItemStatus(button, chosen ? (mounted ? (pinned ? "已选择，贴图中" : "已选择，已挂上") : "已选择") : pinned ? "贴图中" : mounted ? "已挂上" : "待挂");
            };
            button.MouseEnter += delegate { isHovered = true; applyCardSurface(); };
            button.MouseLeave += delegate { isHovered = false; applyCardSurface(); };
            button.Click += delegate
            {
                // 点击即切换：点一下选中，再点一下取消（无需按 Ctrl）；
                // Shift+点击=从上次点击处范围选择（覆盖式）；Ctrl+A 在 PreviewKeyDown 里处理。
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                if (shift && lastClicked != null)
                {
                    int from = ordered.IndexOf(lastClicked), to = ordered.IndexOf(item.Path);
                    if (from >= 0 && to >= 0)
                    {
                        selected.Clear();
                        for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) selected.Add(ordered[i]);
                    }
                }
                else
                {
                    if (!selected.Add(item.Path)) selected.Remove(item.Path);
                }
                lastClicked = item.Path;
                ShowPreview(item);
                foreach (var update in updaters.Values) update();
                UpdateSelection();
            };
            button.DataContext = item;
            button.Content = cardShell; button.Height = Double.NaN; button.Padding = new Thickness(0); button.Margin = new Thickness(5, 0, 5, 12);
            button.Template = choiceTemplate;
            button.FocusVisualStyle = choiceFocusStyle;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.ToolTip = Path.GetFileName(item.Path);
            AutomationProperties.SetName(button, Path.GetFileName(item.Path));
            updateChoice();
            updaters[item.Path] = updateChoice;
            thumbnails.Children.Add(button); choices[item.Path] = button;
        }

        void UpdateThumbnails()
        {
            if (closed) return;
            var previous = visiblePictures.ToArray(); visiblePictures.Clear();
            int rows = (int)Math.Ceiling(ordered.Count / 3.0);
            double rowHeight = rows > 0 ? thumbnails.ActualHeight / rows : 0;
            int first = rowHeight > 0 ? Math.Max(0, (int)Math.Floor(scroll.VerticalOffset / rowHeight) - 1) * 3 : 0;
            int end = rowHeight > 0 ? Math.Min(ordered.Count, ((int)Math.Ceiling((scroll.VerticalOffset + scroll.ViewportHeight) / rowHeight) + 1) * 3) : Math.Min(ordered.Count, 18);
            for (int index = first; index < end; index++)
            {
                var item = choices[ordered[index]].DataContext as CaptureItem;
                if (item == null) continue;
                Image picture;
                if (!pictures.TryGetValue(item, out picture)) continue;
                visiblePictures.Add(picture);
                if (picture.Source != null) continue;
                var cached = item.Image.CachedThumbnail;
                if (cached != null) { picture.Source = cached; continue; }
                if (loadingPictures.Add(picture)) LoadThumbnail(item, picture);
            }
            foreach (var image in previous) if (!visiblePictures.Contains(image)) image.Source = null;
        }

        bool ThumbnailCurrent(CaptureItem item, Image picture, ImageContent content)
        {
            Image current;
            return !closed && visiblePictures.Contains(picture) && item.Image == content && pictures.TryGetValue(item, out current) && current == picture;
        }

        async void LoadThumbnail(CaptureItem item, Image picture)
        {
            ImageContent content = item.Image;
            try
            {
                await thumbnailSlots.WaitAsync();
                try
                {
                    if (!ThumbnailCurrent(item, picture, content)) return;
                    var bitmap = await Task.Run(() => content.Thumbnail);
                    if (ThumbnailCurrent(item, picture, content)) picture.Source = bitmap;
                }
                finally { thumbnailSlots.Release(); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (NotSupportedException) { }
            catch (FormatException) { }
            finally { loadingPictures.Remove(picture); }
        }

        internal static string TimeLabel(DateTime time)
        {
            if (time.Kind == DateTimeKind.Utc) time = time.ToLocalTime();
            return (time.Date == DateTime.Today ? "今天 " : time.ToString("MM-dd ")) + time.ToString("HH:mm");
        }

        async void ShowPreview(CaptureItem item)
        {
            int version = ++previewVersion;
            previewItem = item; previewContent = item == null ? null : item.Image;
            preview.Source = item == null ? null : item.Image.CachedThumbnail;
            previewHint.Visibility = preview.Source == null ? Visibility.Visible : Visibility.Collapsed;
            previewHint.Text = item == null ? "选择图片，查看大图" : "正在加载预览…";
            metadata.Text = item == null ? "" : TimeLabel(item.Written) + " · " + item.Image.PixelWidth + " × " + item.Image.PixelHeight;
            if (item == null || !IsLoaded) return;
            try
            {
                await previewSlot.WaitAsync();
                try
                {
                    if (closed || version != previewVersion) return;
                    ImageContent content = item.Image;
                    var visual = PresentationSource.FromVisual(this);
                    double scale = visual == null ? 1 : visual.CompositionTarget.TransformToDevice.M11;
                    var panel = (Grid)preview.Parent;
                    double width = Math.Max(1, (panel.ActualWidth - preview.Margin.Left - preview.Margin.Right) * scale);
                    double height = Math.Max(1, (panel.RowDefinitions[1].ActualHeight - preview.Margin.Top - preview.Margin.Bottom) * scale);
                    var picture = await Task.Run(() => ReadPreview(item.Path, content, width, height));
                    if (version == previewVersion) { preview.Source = picture; previewHint.Visibility = Visibility.Collapsed; }
                }
                finally { previewSlot.Release(); }
            }
            catch (IOException) { if (version == previewVersion) { preview.Source = null; previewHint.Text = "图片已移动或删除"; previewHint.Visibility = Visibility.Visible; } }
            catch (UnauthorizedAccessException) { if (version == previewVersion) { preview.Source = null; previewHint.Text = "暂时无法读取这张图片"; previewHint.Visibility = Visibility.Visible; } }
            catch (NotSupportedException) { if (version == previewVersion) { preview.Source = null; previewHint.Text = "暂时无法预览这张图片"; previewHint.Visibility = Visibility.Visible; } }
            catch (FormatException) { if (version == previewVersion) { preview.Source = null; previewHint.Text = "暂时无法预览这张图片"; previewHint.Visibility = Visibility.Visible; } }
        }

        static BitmapSource ReadPreview(string path, ImageContent content, double width, double height)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream;
                double ratio = Math.Min(1, Math.Min(width / content.PixelWidth, height / content.PixelHeight));
                if (width / content.PixelWidth < height / content.PixelHeight) bitmap.DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(content.PixelWidth * ratio));
                else bitmap.DecodePixelHeight = Math.Max(1, (int)Math.Ceiling(content.PixelHeight * ratio));
                bitmap.EndInit();
                var color = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                int stride = color.PixelWidth * 4; var pixels = new byte[stride * color.PixelHeight];
                color.CopyPixels(pixels, stride, 0);
                var result = BitmapSource.Create(color.PixelWidth, color.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
                result.Freeze(); return result;
            }
        }

        void SelectAll()
        {
            bool clear = choices.Count > 0 && choices.Keys.All(selected.Contains);
            foreach (string path in choices.Keys)
                if (clear) selected.Remove(path); else selected.Add(path);
            Refresh();
        }

        void UpdateSelection()
        {
            selectionSync = true;
            SelectAllBox.IsEnabled = choices.Count > 0;
            bool all = choices.Count > 0 && choices.Keys.All(selected.Contains);
            SelectAllBox.IsChecked = all;
            selectionSync = false;
            int pending = selected.Count(path => !gallery.Contains(path));
            int mountedCount = selected.Count - pending;
            int room = ropeRoom == null ? int.MaxValue : Math.Max(0, ropeRoom());
            if (selected.Count == 0)
            {
                status.Text = room == int.MaxValue ? "" : (room > 0
                    ? (pendingOnly ? "绳子上还能挂 " + room + " 张" : "选中已挂图可取下，选中待挂图可挂上 · 还能挂 " + room + " 张")
                    : (pendingOnly ? "绳子已挂满，可先去「全部」中取下几张" : "绳子已挂满，选中已挂图片可先取下"));
                HangButton.Content = "挂上绳子";
                HangButton.ToolTip = room == int.MaxValue ? null : (room > 0 ? "还能挂 " + room + " 张" : "绳子已挂满");
                HangButton.IsEnabled = false;
            }
            else if (pending == 0)
            {
                status.Text = "已选 " + mountedCount + " 张（均在绳上）";
                HangButton.Content = "从绳上取下";
                HangButton.ToolTip = "将所选图片放回待挂，腾出绳上空位";
                HangButton.IsEnabled = mountedCount > 0;
            }
            else if (pending == selected.Count)
            {
                status.Text = room == 0
                    ? "已选 " + selected.Count + " 张，绳子已挂满（可先取下几张）"
                    : "已选 " + selected.Count + " 张" + (room == int.MaxValue ? "" : "，绳子上还能挂 " + room + " 张");
                HangButton.Content = room == 0 ? "绳子已满" : "挂上绳子";
                HangButton.ToolTip = room == int.MaxValue ? null : (room > 0 ? "还能挂 " + room + " 张" : "绳子已挂满，可在「全部」中选中已挂图取下");
                HangButton.IsEnabled = room > 0;
            }
            else
            {
                status.Text = room == 0
                    ? "已选 " + selected.Count + " 张（" + pending + " 张待挂 · 绳子已挂满）"
                    : "已选 " + selected.Count + " 张（" + pending + " 张待挂）" + (room == int.MaxValue ? "" : "，还能挂 " + room + " 张");
                HangButton.Content = room == 0 ? "绳子已满" : ("挂上 " + Math.Min(pending, room) + " 张待挂");
                HangButton.ToolTip = room == 0 ? "绳子已挂满，无法继续挂上" : "仅挂上其中待挂的图片，已挂上的保持不变";
                HangButton.IsEnabled = room > 0;
            }
            DeleteButton.IsEnabled = selected.Count > 0;
        }

        void Mount()
        {
            var pendingItems = gallery.Collected.Where(i => selected.Contains(i.Path) && !gallery.Contains(i.Path)).ToArray();
            if (pendingItems.Length == 0)
            {
                // 只选中了已在绳上的图：点击「从绳上取下」将其放回待挂，腾出绳上空位。
                var mountedItems = gallery.Collected.Where(i => selected.Contains(i.Path) && gallery.Contains(i.Path)).ToArray();
                if (mountedItems.Length == 0) return;
                mounting = true;
                try { foreach (var item in mountedItems) act(ShotAction.Remove, item); }
                finally { mounting = false; }
                selected.Clear();
                Refresh();
                status.Text = "已从绳上取下 " + mountedItems.Length + " 张";
                return;
            }
            // 绳子容量有限：一次只挂到满，剩下的留在篮子并保持选中，避免刚挂上又被挤下来。
            int room = ropeRoom == null ? pendingItems.Length : Math.Max(0, ropeRoom());
            var mount = pendingItems.Take(room).ToArray();
            mounting = true;
            try { foreach (var item in mount) hang(item); }
            finally { mounting = false; }
            selected.RemoveWhere(path => gallery.Contains(path));
            Refresh();
            status.Text = mount.Length == 0 ? "绳子上已经挂满，先取下几张再挂"
                : "已挂上 " + mount.Length + " 张" + (mount.Length < pendingItems.Length ? " · 绳子已满，其余 " + (pendingItems.Length - mount.Length) + " 张保持选中" : "");
        }

        void DeleteSelected()
        {
            var items = gallery.Collected.Where(item => selected.Contains(item.Path)).ToArray();
            if (items.Length == 0) return;
            mounting = true;
            try { foreach (var item in items) act(ShotAction.Trash, item); }
            finally { mounting = false; Refresh(); }
            int removed = items.Count(item => !gallery.Collected.Contains(item));
            status.Text = "已删除 " + removed + " 张" + (removed < items.Length ? " · " + (items.Length - removed) + " 张未删除" : "");
        }
    }
}
