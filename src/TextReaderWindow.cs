using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ScreenLine
{
    internal sealed class TextReaderWindow : Window
    {
        internal readonly TextBox FullText;
        public TextReaderWindow(TextItem item, StateStore store, Action<string> onSave = null)
        {
            bool isNew = item == null || string.IsNullOrEmpty(item.Content);
            string initial = item == null ? "" : (item.Content ?? "");
            Title = (isNew ? "新建文字" : "文字详情") + " · PickSnap"; Width = 620; Height = 500; MinWidth = 420; MinHeight = 300;
            var screen = WindowsNative.ScreenAtPointer(); double scale = WindowsNative.MonitorScale(screen);
            Width = Math.Min(Width, screen.WorkingArea.Width / scale - 24); Height = Math.Min(Height, screen.WorkingArea.Height / scale - 24); MinWidth = Math.Min(MinWidth, Width); MinHeight = Math.Min(MinHeight, Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = false; ShowInTaskbar = true;
            FontFamily = LightTheme.UiFont; Background = LightTheme.Brush("#FFFFFF"); Foreground = LightTheme.Brush("#283343");
            LightTheme.Polish(this);
            var body = new Grid { Margin = new Thickness(24) }; body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition()); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            heading.Children.Add(new TextBlock { Text = isNew ? "新建文字" : "文字详情", FontSize = 20, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (onSave != null) heading.Children.Add(new TextBlock { Text = "可直接编辑，自动保存", FontSize = 12, Foreground = LightTheme.Brush("#65717F"), Margin = new Thickness(12, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(heading);
            FullText = new TextBox { Text = initial, IsReadOnly = onSave == null, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12, 10, 12, 10), FontSize = 14, Background = LightTheme.Brush("#F5F7FA"), Foreground = Foreground, BorderBrush = LightTheme.Brush("#DCE2EA"), UndoLimit = 64, UseLayoutRounding = false, SnapsToDevicePixels = false };
            FullText.Style = LightTheme.FieldStyle;
            FullText.SpellCheck.IsEnabled = false;
            System.Windows.Media.TextOptions.SetTextFormattingMode(FullText, System.Windows.Media.TextFormattingMode.Ideal);
            Loaded += delegate
            {
                FullText.Focus();
                if (onSave != null) { FullText.Select(FullText.Text.Length, 0); FullText.ScrollToEnd(); }
                else { FullText.Select(0, 0); FullText.ScrollToHome(); }
            };
            System.Windows.Automation.AutomationProperties.SetName(FullText, "完整文字内容"); Grid.SetRow(FullText, 1); body.Children.Add(FullText);
            var footer = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            var summary = new TextBlock { Text = initial.Length + " 字符 · " + (onSave != null ? "已自动保存 · Ctrl+S 保存" : "可选择文字复制"), Foreground = LightTheme.Brush("#65717F"), VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(summary);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var copy = LightTheme.Button(onSave != null ? "复制" : "复制全文", delegate { }, onSave != null ? null : "primary");
            actions.Children.Add(copy);
            string savedText = initial;
            var autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            Action commit = delegate
            {
                autoSaveTimer.Stop();
                if (onSave == null) return;
                string current = FullText.Text ?? "";
                if (current == savedText) return;
                try { onSave(current); savedText = current; summary.Text = current.Length + " 字符 · 已自动保存 · Ctrl+S 保存"; }
                catch (Exception error) { if (store != null) store.Log(error); }
            };
            autoSaveTimer.Tick += delegate { commit(); };
            if (onSave != null)
            {
                var saveBtn = LightTheme.Button("保存", delegate { commit(); Close(); }, "primary");
                saveBtn.Margin = new Thickness(8, 0, 0, 0);
                actions.Children.Add(saveBtn);
            }
            var summaryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            summaryTimer.Tick += delegate
            {
                summaryTimer.Stop();
                string current = FullText.Text ?? "";
                summary.Text = current.Length + " 字符 · " + (onSave != null ? (current == savedText ? "已自动保存 · Ctrl+S 保存" : "编辑中 · Ctrl+S 保存") : "可选择文字复制");
                bool hasText = !string.IsNullOrWhiteSpace(current);
                if (copy.IsEnabled != hasText) copy.IsEnabled = hasText;
            };
            FullText.TextChanged += delegate
            {
                summaryTimer.Stop(); summaryTimer.Start();
                if (onSave != null) { autoSaveTimer.Stop(); autoSaveTimer.Start(); }
            };
            Closing += delegate { commit(); };
            Closed += delegate { summaryTimer.Stop(); autoSaveTimer.Stop(); };
            copy.IsEnabled = !string.IsNullOrWhiteSpace(initial);
            Action copyAll = async delegate
            {
                string current = FullText.Text;
                if (string.IsNullOrWhiteSpace(current)) return;
                copy.IsEnabled = false;
                try { var data = new DataObject(); data.SetText(current); data.SetData(ClipboardRules.OwnFormat, "1"); await WindowsClipboard.Write(data); copy.Content = "已复制"; }
                catch (Exception error) { if (store != null) store.Log(error); copy.Content = "复制失败，重试"; }
                finally { copy.IsEnabled = !string.IsNullOrWhiteSpace(FullText.Text); }
            };
            copy.Click += delegate { copyAll(); };
            footer.Children.Add(actions); Grid.SetRow(footer, 2); body.Children.Add(footer); Content = body;
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S && onSave != null)
                {
                    e.Handled = true; commit(); Close();
                }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C && FullText.SelectionLength == 0 && copy.IsEnabled)
                {
                    e.Handled = true; copyAll();
                }
            };
        }
    }
}
