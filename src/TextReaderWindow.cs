using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ScreenLine
{
    internal sealed class TextReaderWindow : Window
    {
        const string NewNoteKey = "__new__";
        static readonly Dictionary<string, TextReaderWindow> openReaders = new Dictionary<string, TextReaderWindow>(StringComparer.Ordinal);
        internal readonly TextBox FullText;
        internal readonly TextBlock SummaryText;
        Func<bool> flushPending;
        string trackedId;
        bool skipCommit;

        internal static bool FocusOpen(string id)
        {
            TextReaderWindow existing;
            if (string.IsNullOrEmpty(id) || !openReaders.TryGetValue(id, out existing) || !existing.IsLoaded) return false;
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return true;
        }

        internal static bool FocusNew() { return FocusOpen(NewNoteKey); }

        internal static bool FlushAndClose(IEnumerable<string> ids)
        {
            if (ids == null) return true;
            foreach (string id in ids)
            {
                TextReaderWindow existing;
                if (string.IsNullOrEmpty(id) || !openReaders.TryGetValue(id, out existing)) continue;
                if (existing.flushPending != null && !existing.flushPending()) return false;
                existing.skipCommit = true;
                existing.Close();
            }
            return true;
        }

        internal void TrackCreated(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            TextReaderWindow current;
            if (trackedId == NewNoteKey && openReaders.TryGetValue(NewNoteKey, out current) && current == this)
                openReaders.Remove(NewNoteKey);
            trackedId = id;
            openReaders[trackedId] = this;
        }

        public TextReaderWindow(TextItem item, StateStore store, Func<string, bool> onSave = null)
        {
            trackedId = item == null ? (onSave != null ? NewNoteKey : null) : item.Id;
            if (!string.IsNullOrEmpty(trackedId)) openReaders[trackedId] = this;
            bool isNew = item == null || string.IsNullOrEmpty(item.Content);
            string initial = item == null ? "" : (item.Content ?? "");
            Title = (isNew ? "新建文字" : "文字详情") + " · PickSnap"; Width = 620; Height = 500; MinWidth = 420; MinHeight = 300;
            var screen = WindowsNative.ScreenAtPointer(); double scale = WindowsNative.MonitorScale(screen);
            Width = Math.Min(Width, screen.WorkingArea.Width / scale - 24); Height = Math.Min(Height, screen.WorkingArea.Height / scale - 24); MinWidth = Math.Min(MinWidth, Width); MinHeight = Math.Min(MinHeight, Height);
            LightTheme.CenterOnPointerScreen(this); Topmost = false; ShowInTaskbar = true;
            FontFamily = LightTheme.UiFont; Background = LightTheme.Brush("#FFFFFF"); Foreground = LightTheme.Brush("#283343");
            LightTheme.Polish(this);
            var body = new Grid(); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition()); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24, 18, 24, 14) };
            heading.Children.Add(new TextBlock { Text = isNew ? "新建文字" : "文字详情", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = LightTheme.Brush("#1F2937"), VerticalAlignment = VerticalAlignment.Center });
            if (onSave != null) heading.Children.Add(new TextBlock { Text = "可直接编辑，自动保存", FontSize = 12, Foreground = LightTheme.Brush("#667085"), Margin = new Thickness(12, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(heading);
            FullText = new TextBox { Text = initial, IsReadOnly = onSave == null, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(24, 0, 24, 16), Padding = new Thickness(16, 13, 16, 13), FontSize = 14, Background = LightTheme.Brush("#F9FAFB"), Foreground = Foreground, BorderBrush = LightTheme.Brush("#ECEEF2"), UndoLimit = 64, UseLayoutRounding = false, SnapsToDevicePixels = false };
            FullText.Style = LightTheme.FieldStyle;
            FullText.GotKeyboardFocus += delegate { FullText.Background = LightTheme.Brush("#FFFFFF"); };
            FullText.LostKeyboardFocus += delegate { FullText.Background = LightTheme.Brush("#F9FAFB"); };
            FullText.SpellCheck.IsEnabled = false;
            System.Windows.Media.TextOptions.SetTextFormattingMode(FullText, System.Windows.Media.TextFormattingMode.Ideal);
            System.Windows.Media.TextOptions.SetTextRenderingMode(FullText, System.Windows.Media.TextRenderingMode.Grayscale);
            Loaded += delegate
            {
                FullText.Focus();
                if (onSave != null) { FullText.Select(FullText.Text.Length, 0); FullText.ScrollToEnd(); }
                else { FullText.Select(0, 0); FullText.ScrollToHome(); }
            };
            System.Windows.Automation.AutomationProperties.SetName(FullText, "完整文字内容"); Grid.SetRow(FullText, 1); body.Children.Add(FullText);
            var footer = new Grid();
            var summary = SummaryText = new TextBlock { Text = initial.Length + " 字符 · " + (onSave != null ? "已自动保存 · Ctrl+S 保存" : "可选择文字复制"), FontSize = 12, Foreground = LightTheme.Brush("#667085"), VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(summary);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var copy = LightTheme.Button(onSave != null ? "复制" : "复制全文", delegate { }, onSave != null ? null : "primary");
            actions.Children.Add(copy);
            string savedText = initial;
            bool saveFailed = false;
            bool closeWarned = false;
            var autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            Func<bool> commit = delegate
            {
                autoSaveTimer.Stop();
                if (onSave == null || skipCommit) return true;
                string current = FullText.Text ?? "";
                if (string.IsNullOrWhiteSpace(current))
                {
                    saveFailed = false;
                    closeWarned = false;
                    summary.Foreground = LightTheme.Brush("#65717F");
                    summary.Text = isNew ? "0 字符 · 输入内容后自动保存 · Ctrl+S 保存" : "内容为空，未覆盖原便签（删除请回到信封列表）";
                    return true;
                }
                if (current == savedText && !saveFailed) return true;
                try
                {
                    if (onSave(current))
                    {
                        savedText = current;
                        saveFailed = false;
                        closeWarned = false;
                        summary.Foreground = LightTheme.Brush("#65717F");
                        summary.Text = current.Length + " 字符 · 已自动保存 · Ctrl+S 保存";
                        return true;
                    }
                    saveFailed = true;
                    summary.Foreground = LightTheme.Brush("#C14B47");
                    summary.Text = "原便签已被移除或超出保留上限，当前修改未保存（可点击「复制」带走）";
                    return false;
                }
                catch (Exception error)
                {
                    if (store != null) store.Log(error);
                    saveFailed = true;
                    summary.Foreground = LightTheme.Brush("#C14B47");
                    summary.Text = "保存未完成，请重试或点击「复制」带走";
                    return false;
                }
            };
            flushPending = commit;
            autoSaveTimer.Tick += delegate { commit(); };
            if (onSave != null)
            {
                var saveBtn = LightTheme.Button("保存", delegate { if (commit()) Close(); }, "primary");
                saveBtn.Margin = new Thickness(8, 0, 0, 0);
                actions.Children.Add(saveBtn);
            }
            var summaryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            summaryTimer.Tick += delegate
            {
                summaryTimer.Stop();
                string current = FullText.Text ?? "";
                bool hasText = !string.IsNullOrWhiteSpace(current);
                if (copy.IsEnabled != hasText) copy.IsEnabled = hasText;
                if (saveFailed) return;
                summary.Foreground = LightTheme.Brush("#65717F");
                summary.Text = onSave == null ? current.Length + " 字符 · 可选择文字复制"
                    : !hasText ? (isNew ? "0 字符 · 输入内容后自动保存 · Ctrl+S 保存" : "内容为空，未覆盖原便签（删除请回到信封列表）")
                    : current.Length + " 字符 · " + (current == savedText ? "已自动保存 · Ctrl+S 保存" : "编辑中 · Ctrl+S 保存");
            };
            FullText.TextChanged += delegate
            {
                closeWarned = false;
                summaryTimer.Stop(); summaryTimer.Start();
                if (onSave != null) { autoSaveTimer.Stop(); autoSaveTimer.Start(); }
            };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (skipCommit) return;
                if (!commit() && !closeWarned)
                {
                    closeWarned = true;
                    e.Cancel = true;
                    summary.Foreground = LightTheme.Brush("#C14B47");
                    summary.Text = "当前修改未保存，请先点「复制」带走或「保存」重试（再次关闭将放弃）";
                }
            };
            var copyReset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            string copyLabel = onSave != null ? "复制" : "复制全文";
            copyReset.Tick += delegate { copyReset.Stop(); copy.Content = copyLabel; };
            Closed += delegate
            {
                if (!string.IsNullOrEmpty(trackedId))
                {
                    TextReaderWindow current;
                    if (openReaders.TryGetValue(trackedId, out current) && current == this) openReaders.Remove(trackedId);
                }
                summaryTimer.Stop(); autoSaveTimer.Stop(); copyReset.Stop();
            };
            copy.IsEnabled = !string.IsNullOrWhiteSpace(initial);
            Action copyAll = async delegate
            {
                string current = FullText.Text;
                if (string.IsNullOrWhiteSpace(current)) return;
                copy.IsEnabled = false;
                try { var data = new DataObject(); data.SetText(current); data.SetData(ClipboardRules.OwnFormat, "1"); await WindowsClipboard.Write(data); copy.Content = "已复制"; copyReset.Stop(); copyReset.Start(); }
                catch (Exception error) { if (store != null) store.Log(error); copy.Content = "复制失败，重试"; }
                finally { copy.IsEnabled = !string.IsNullOrWhiteSpace(FullText.Text); }
            };
            copy.Click += delegate { copyAll(); };
            footer.Children.Add(actions);
            var footerBar = new Border { Background = LightTheme.Brush("#F9FAFC"), BorderBrush = LightTheme.Brush("#E6E8EE"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 12, 24, 12), Child = footer };
            Grid.SetRow(footerBar, 2); body.Children.Add(footerBar); Content = body;
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S && onSave != null)
                {
                    e.Handled = true; if (commit()) Close();
                }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C && FullText.SelectionLength == 0 && copy.IsEnabled)
                {
                    e.Handled = true; copyAll();
                }
            };
        }
    }
}
