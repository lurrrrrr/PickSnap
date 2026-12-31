using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ScreenLine
{
    internal sealed class SettingsWindow : Window
    {
        readonly DesktopController controller;
        internal readonly ListBox Navigation = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0) };
        readonly StackPanel page = new StackPanel();
        readonly System.Collections.Generic.List<ComboBox> choices = new System.Collections.Generic.List<ComboBox>();
        readonly ScrollViewer pageScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        readonly TextBlock feedback = new TextBlock { Text = "", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = LightTheme.Brush("#65717F") };
        internal string CurrentPage { get; private set; }
        internal static readonly string[] Pages = { "常规与外观", "键盘快捷键", "收集与清理", "更新与卸载" };
        const double ControlWidth = 200;
        internal TextBlock UpdateStatusText { get; private set; }
        internal Button CheckUpdateButton { get; private set; }
        internal Button ViewUpdateButton { get; private set; }
        Button releasePageLink;
        TextBlock updateTime;
        ProgressBar updateProgress;

        internal SettingsWindow(DesktopController controller)
        {
            this.controller = controller;
            Title = "设置 · PickSnap"; FontFamily = LightTheme.UiFont; FontSize = 13;
            Background = LightTheme.Brush("#F4F5F7"); Foreground = LightTheme.Brush("#283343");
            var screen = WindowsNative.ScreenAtPointer(); double dpi = WindowsNative.MonitorScale(screen);
            Width = Math.Min(900, screen.WorkingArea.Width / dpi - 32); Height = Math.Min(700, screen.WorkingArea.Height / dpi - 32);
            MinWidth = Math.Min(760, Width); MinHeight = Math.Min(420, Height);
            LightTheme.CenterOnPointerScreen(this); Topmost = false;
            LightTheme.Polish(this); System.Windows.Automation.AutomationProperties.SetAutomationId(this, "PickSnapSettings");
            var root = new Grid(); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(192) }); body.ColumnDefinitions.Add(new ColumnDefinition());
            var navigation = new StackPanel { Margin = new Thickness(12, 22, 12, 16) };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 22) };
            var iconSource = LightTheme.AppIcon();
            if (iconSource != null)
            {
                var iconImg = new Image { Source = iconSource, Width = 20, Height = 20, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);
                brand.Children.Add(iconImg);
            }
            brand.Children.Add(new TextBlock { Text = "PickSnap", FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            navigation.Children.Add(brand);
            Navigation.ItemContainerStyle = LightTheme.NavigationItemStyle;
            TextOptions.SetTextRenderingMode(Navigation, TextRenderingMode.Grayscale);
            for (int i = 0; i < Pages.Length; i++)
            {
                var item = new Grid();
                var letters = new Grid { Width = 96, HorizontalAlignment = HorizontalAlignment.Center };
                for (int c = 0; c < Pages[i].Length; c++)
                {
                    if (c > 0) letters.ColumnDefinitions.Add(new ColumnDefinition());
                    letters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var letter = new TextBlock { Text = Pages[i][c].ToString(), FontFamily = new FontFamily("Microsoft YaHei"), FontWeight = FontWeights.Normal, FontSize = 16 };
                    letter.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) });
                    Grid.SetColumn(letter, c * 2); letters.Children.Add(letter);
                }
                item.Children.Add(letters);
                var entry = new ListBoxItem { Content = item };
                System.Windows.Automation.AutomationProperties.SetName(entry, Pages[i]);
                Navigation.Items.Add(entry);
            }
            Navigation.SelectionChanged += delegate { if (Navigation.SelectedIndex >= 0) { CurrentPage = Pages[Navigation.SelectedIndex]; RefreshPage(); } };
            System.Windows.Automation.AutomationProperties.SetName(Navigation, "设置分类");
            navigation.Children.Add(Navigation);
            var rail = new Border { Background = LightTheme.Brush("#FFFFFF"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(0, 0, 1, 0), Child = navigation }; body.Children.Add(rail);
            page.Margin = new Thickness(28, 22, 26, 24);
            pageScroll.Content = page;
            LightTheme.KeepScrollSteadyOnClick(pageScroll, page);
            Grid.SetColumn(pageScroll, 1); body.Children.Add(pageScroll); root.Children.Add(body);
            feedback.Margin = new Thickness(16, 0, 0, 0); feedback.TextWrapping = TextWrapping.Wrap; feedback.TextAlignment = TextAlignment.Right;
            Content = root; SelectPage(Pages[0]);
            Loaded += delegate { Dispatcher.BeginInvoke(new Action(pageScroll.ScrollToTop), System.Windows.Threading.DispatcherPriority.ContextIdle); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Escape) return;
                var open = choices.FirstOrDefault(box => box.IsDropDownOpen);
                if (open != null) open.IsDropDownOpen = false; else Close();
                e.Handled = true;
            };
        }
        internal void SelectPage(string name) { int index = Array.IndexOf(Pages, name == "快捷键" ? "键盘快捷键" : name); Navigation.SelectedIndex = index < 0 ? 0 : index; }
        internal void RefreshPage()
        {
            CheckUpdateButton = null; ViewUpdateButton = null; UpdateStatusText = null;
            var oldHeader = feedback.Parent as Panel; if (oldHeader != null) oldHeader.Children.Remove(feedback);
            page.Children.Clear(); choices.Clear(); var state = controller.Gallery.Store.State;
            feedback.Text = ""; feedback.Visibility = Visibility.Collapsed;
            var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition());
            header.Children.Add(new TextBlock { Text = CurrentPage, FontSize = 23, FontWeight = FontWeights.SemiBold }); Grid.SetColumn(feedback, 1); header.Children.Add(feedback); page.Children.Add(header);
            if (CurrentPage == Pages[0])
            {
                Description("让绳子按你的习惯出现");
                var screens = WindowsNative.Screens;
                int selected = Array.FindIndex(screens, s => s.DeviceName == state.DisplayDevice);
                var options = new[] { "跟随鼠标" }.Concat(screens.Select((s, i) => "屏幕 " + (i + 1) + (s.Primary ? " · 主屏" : ""))).ToArray();
                bool disconnected = !string.IsNullOrEmpty(state.DisplayDevice) && selected < 0;
                if (disconnected) { options = options.Concat(new[] { "原屏幕（未连接）" }).ToArray(); selected = options.Length - 2; }
                string detail = disconnected ? "原屏幕未连接，暂用主屏；重连后恢复" : "跟随鼠标，或始终显示在固定屏幕";

                Card(
                    MakeSwitch("鼠标移到顶部时展开", "关闭后仍可通过快捷键或托盘图标显示", () => !state.NoHoverReveal, v => controller.SetPreference(() => state.NoHoverReveal, x => state.NoHoverReveal = x, !v)),
                    MakeChoice("顶部触发范围", "只在所选区域响应，减少误展开", new[] { "屏幕中段 · 30%～70%", "偏左区域 · 8%～40%", "整个顶边 · 0%～100%" }, state.RevealZone == "full" ? 2 : state.RevealZone == "left" ? 1 : 0, i => controller.SetPreference(() => state.RevealZone, v => state.RevealZone = v, i == 2 ? "full" : i == 1 ? "left" : "center")),
                    MakeChoice("停留时间", "停留越久，越不容易误展开", new[] { "快速 · 250 毫秒", "适中 · 450 毫秒", "从容 · 750 毫秒", "防误触 · 1 秒" }, state.RevealDelayMs <= 250 ? 0 : state.RevealDelayMs <= 450 ? 1 : state.RevealDelayMs <= 750 ? 2 : 3, i => controller.SetPreference(() => state.RevealDelayMs, v => state.RevealDelayMs = v, new[] { 250, 450, 750, 1000 }[i])),
                    MakeSwitch("悬停放大预览", "停在图片上时显示大图", () => state.HoverPreview, v => controller.SetPreference(() => state.HoverPreview, x => state.HoverPreview = x, v)),
                    MakeChoice("显示屏幕", detail, options, selected + 1, i => { if (i <= screens.Length) controller.SelectScreen(i == 0 ? null : screens[i - 1].DeviceName); }),
                    MakeSwitch("开机启动", "登录 Windows 后启动 PickSnap", () => controller.StartupEnabled, controller.SetStartup),
                    MakeAction("绳子主题与配色", "五套绳子主题，支持浅色、深色和跟随系统", "调整外观", controller.ShowAppearance));
            }
            else if (CurrentPage == Pages[1])
            {
                Description("点击修改，按下你想使用的组合键");
                Card(
                    MakeAction("显示 / 收起绳子", ShortcutWindow.Label(state.ToggleModifiers, state.ToggleKey) + (controller.ToggleShortcutAvailable ? " · 已生效" : " · 未生效，请更换组合键"), "修改快捷键", () => controller.EditShortcut(true)),
                    MakeAction("区域截图", ShortcutWindow.Label(state.CaptureModifiers, state.CaptureKey) + (controller.CaptureShortcutAvailable ? " · 已生效" : " · 未生效，请更换组合键"), "修改快捷键", () => controller.EditShortcut(false)));
            }
            else if (CurrentPage == Pages[2])
            {
                Description("选择要收集的内容，也可以随时从托盘开关");
                Card(
                    MakeSwitch("收集图片", "系统截图和复制的图片会自动挂上绳子", () => controller.Captures.CollectClipboard, controller.SetClipboardImages),
                    MakeSwitch("收集文字", "保留最近 100 条复制的文字", () => controller.Texts.CollectClipboard, controller.SetClipboardText),
                    MakeSwitch("自动清理 7 天前的旧图", "超过 7 天未修改的图片会移入回收站", () => state.AutoPurge, controller.SetAutoPurge),
                    MakeAction("收集文件夹", controller.Gallery.Store.Inbox, "打开文件夹", () => WindowsShell.OpenInbox(controller.Gallery.Store)));
            }
            else
            {
                Description("PickSnap 的版本与应用管理");
                BuildUpdateCard();
                Card(
                    MakeAction("版本说明与手动下载", "在 GitHub 查看正式版本与更新说明", "打开发布页", () => Process.Start(new ProcessStartInfo(AppUpdates.Repository + "/releases/latest") { UseShellExecute = true })),
                    MakeAction("桌面快捷方式", "在桌面添加 PickSnap 图标", "创建快捷方式", controller.RebuildShortcut, null, "桌面快捷方式已创建"),
                    MakeAction("卸载 PickSnap", "移除程序，可选择保留图片和设置", "卸载选项", controller.Uninstall, "danger"));
            }
            pageScroll.ScrollToTop();
        }
        void Description(string value) { page.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 20, Foreground = LightTheme.Brush("#65717F"), Margin = new Thickness(0, 0, 0, 14) }); }
        void Card(params UIElement[] rows)
        {
            var stack = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0) stack.Children.Add(new Border { Height = 1, Background = LightTheme.Brush("#F1F3F6"), Margin = new Thickness(18, 0, 18, 0) });
                stack.Children.Add(rows[i]);
            }
            page.Children.Add(new Border
            {
                Background = LightTheme.Brush("#FFFFFF"),
                BorderBrush = LightTheme.Brush("#E6E8EE"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(0, 0, 0, 12),
                Child = stack
            });
        }
        void BuildUpdateCard()
        {
            var body = new StackPanel();
            var heading = new Grid(); heading.ColumnDefinitions.Add(new ColumnDefinition()); heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock { Text = "PickSnap", FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            left.Children.Add(new Border { Background = LightTheme.Brush("#F2F4F7"), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1.5, 7, 1.5), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "v" + AppUpdates.CurrentVersion, FontSize = 12, Foreground = LightTheme.Brush("#65717F") } });
            heading.Children.Add(left);
            CheckUpdateButton = UniformButton("检查更新", delegate { });
            CheckUpdateButton.Click += async delegate { await controller.CheckForUpdates(true); };
            Grid.SetColumn(CheckUpdateButton, 1); heading.Children.Add(CheckUpdateButton); body.Children.Add(heading);
            UpdateStatusText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 21, Margin = new Thickness(0, 12, 0, 4) }; body.Children.Add(UpdateStatusText);
            updateTime = new TextBlock { Foreground = LightTheme.Brush("#65717F"), FontSize = 12 }; body.Children.Add(updateTime);
            updateProgress = new ProgressBar { Height = 3, IsIndeterminate = true, Foreground = LightTheme.Brush("#3B6EB5"), Margin = new Thickness(0, 10, 0, 0) }; body.Children.Add(updateProgress);
            ViewUpdateButton = LightTheme.Button("查看更新说明 ›", controller.ShowUpdate); ViewUpdateButton.Style = LightTheme.LinkStyle; ViewUpdateButton.Width = ControlWidth; ViewUpdateButton.HorizontalAlignment = HorizontalAlignment.Right; ViewUpdateButton.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(ViewUpdateButton);
            releasePageLink = LightTheme.Button("打开发布页 ›", delegate { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppUpdates.Repository + "/releases") { UseShellExecute = true }); });
            releasePageLink.Style = LightTheme.LinkStyle; releasePageLink.Width = ControlWidth; releasePageLink.HorizontalAlignment = HorizontalAlignment.Right; releasePageLink.Margin = new Thickness(0, 6, 0, 0); releasePageLink.Visibility = Visibility.Collapsed; body.Children.Add(releasePageLink);
            page.Children.Add(new Border { Background = LightTheme.Brush("#FFFFFF"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 16, 18, 16), Margin = new Thickness(0, 0, 0, 12), Child = body });
            RefreshUpdateStatus();
        }
        internal void RefreshUpdateStatus()
        {
            if (CheckUpdateButton == null || UpdateStatusText == null) return;
            var result = controller.LastUpdateCheck; bool checking = result.Phase == UpdateCheckPhase.Checking;
            CheckUpdateButton.IsEnabled = !checking; CheckUpdateButton.Content = checking ? "检查中…" : result.Phase == UpdateCheckPhase.Failed ? "重新检查" : "检查更新";
            System.Windows.Automation.AutomationProperties.SetName(CheckUpdateButton, checking ? "正在检查更新" : "检查更新");
            UpdateStatusText.Text = result.Message;
            UpdateStatusText.Foreground = LightTheme.Brush(result.Phase == UpdateCheckPhase.Failed ? "#C14B47" : result.Phase == UpdateCheckPhase.Current ? "#2E7D46" : "#343D49");
            updateTime.Text = result.CheckedAt == default(DateTime) ? "" : "上次检查 " + result.CheckedAt.ToString("MM-dd HH:mm");
            updateProgress.Visibility = checking ? Visibility.Visible : Visibility.Collapsed;
            ViewUpdateButton.Visibility = result.Phase == UpdateCheckPhase.Available ? Visibility.Visible : Visibility.Collapsed;
            if (releasePageLink != null) releasePageLink.Visibility = result.Phase == UpdateCheckPhase.Failed ? Visibility.Visible : Visibility.Collapsed;
        }
        void SetFeedback(string message) { feedback.Text = message; feedback.Visibility = Visibility.Visible; }
        void Try(Action action, string success = null) { try { action(); if (success != null) SetFeedback(success); feedback.Foreground = LightTheme.Brush("#65717F"); } catch (Exception error) { controller.Gallery.Store.Log(error); SetFeedback(error.Message); feedback.Foreground = LightTheme.Brush("#C14B47"); } }
        static Button UniformButton(string label, Action action, string kind = null)
        {
            var button = LightTheme.Button(label, action, kind);
            button.Width = ControlWidth; button.Height = 36;
            return button;
        }
        UIElement MakeSwitch(string title, string detail, Func<bool> read, Action<bool> change)
        {
            var box = new SwitchBox { IsChecked = read(), VerticalAlignment = VerticalAlignment.Center, MinHeight = 36, Style = LightTheme.SwitchStyle };
            System.Windows.Automation.AutomationProperties.SetName(box, title);
            bool updating = false;
            RoutedEventHandler handler = delegate { if (updating) return; Try(() => change(box.IsChecked == true), "已保存"); updating = true; box.IsChecked = read(); updating = false; UpdateHoverChoices(); };
            box.Checked += handler; box.Unchecked += handler; return Row(title, detail, box);
        }
        void UpdateHoverChoices()
        {
            foreach (var choice in choices)
                if ((string)choice.Tag == "顶部触发范围" || (string)choice.Tag == "停留时间")
                {
                    choice.IsEnabled = !controller.Gallery.Store.State.NoHoverReveal;
                    choice.Opacity = choice.IsEnabled ? 1 : 0.48;
                    choice.ToolTip = choice.IsEnabled ? null : "开启“鼠标移到顶部时展开”后可设置";
                }
        }
        UIElement MakeChoice(string title, string detail, string[] options, int selected, Action<int> change)
        {
            var box = new ComboBox { ItemsSource = options, SelectedIndex = selected, Width = ControlWidth, HorizontalContentAlignment = HorizontalAlignment.Left, Height = 36, VerticalContentAlignment = VerticalAlignment.Center, Style = LightTheme.ChoiceStyle };
            box.Tag = title;
            choices.Add(box);
            UpdateHoverChoices();
            System.Windows.Automation.AutomationProperties.SetName(box, title);
            int previous = selected; bool updating = false;
            box.SelectionChanged += delegate { if (updating) return; int next = box.SelectedIndex; try { change(next); previous = next; SetFeedback("已保存"); } catch (Exception error) { updating = true; box.SelectedIndex = previous; updating = false; SetFeedback(error.Message); } };
            return Row(title, detail, box);
        }
        UIElement MakeAction(string title, string detail, string label, Action action, string kind = null, string success = null)
        {
            return Row(title, detail, UniformButton(label, () => Try(action, success), kind));
        }
        UIElement Row(string title, string detail, FrameworkElement control)
        {
            var row = new Grid { Margin = new Thickness(18, 12, 18, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ControlWidth) });
            var labels = new StackPanel { Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(detail)) labels.Children.Add(new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 20, Foreground = LightTheme.Brush("#65717F"), Margin = new Thickness(0, 3, 0, 0) });
            row.Children.Add(labels);
            control.VerticalAlignment = VerticalAlignment.Center;
            control.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            return row;
        }
    }
}
