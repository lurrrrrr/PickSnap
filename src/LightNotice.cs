using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ScreenLine
{
    internal sealed class LightNotice : Window
    {
        readonly DispatcherTimer timer;
        TimeSpan remaining;
        DateTime startedAt;

        // plain=true：纯文字轻提示（无标题行、无关闭按钮），按秒数自动消失——用于「已是最新版」这类一两句话的确认。
        public LightNotice(string message, int seconds = 5, bool plain = false)
        {
            remaining = TimeSpan.FromSeconds(Math.Max(1, Math.Min(seconds, 5)));
            timer = new DispatcherTimer { Interval = remaining };
            Title = "PickSnap 提示";
            AutomationProperties.SetAutomationId(this, "LightNotice");
            Width = plain ? 300 : 380; SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent;
            LightTheme.SoftwareRender(this);
            ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            FontFamily = LightTheme.UiFont;
            LightTheme.Polish(this);
            var content = new StackPanel();
            if (!plain)
            {
                var heading = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                heading.Children.Add(new TextBlock { Text = "PickSnap", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = LightTheme.Brush("#283343"), VerticalAlignment = VerticalAlignment.Center });
                var close = LightTheme.Button("", Close, "quiet");
                close.Content = LightTheme.CloseIcon();
                close.Width = close.Height = 24; close.MinWidth = 0; close.Padding = new Thickness(0);
                close.HorizontalAlignment = HorizontalAlignment.Right;
                AutomationProperties.SetName(close, "关闭提示");
                heading.Children.Add(close); content.Children.Add(heading);
            }
            content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 21, Foreground = LightTheme.Brush("#65717F"), HorizontalAlignment = plain ? HorizontalAlignment.Center : HorizontalAlignment.Left });
            var card = LightTheme.Card(content); card.Padding = plain ? new Thickness(18, 10, 18, 11) : new Thickness(20, 16, 20, 18);
            Content = card;
            SourceInitialized += delegate { WindowsNative.PrepareOverlay(new WindowInteropHelper(this).Handle); };
            Loaded += delegate { Left = SystemParameters.WorkArea.Right - ActualWidth - 8; Top = SystemParameters.WorkArea.Bottom - ActualHeight - 8; startedAt = DateTime.UtcNow; timer.Start(); };
            // 带关闭按钮的提示悬停时暂停倒计时，移出后按剩余时间继续（至少保留 1 秒），不反复重置成完整时长。
            if (!plain)
            {
                MouseEnter += delegate
                {
                    if (!timer.IsEnabled) return;
                    timer.Stop();
                    remaining -= DateTime.UtcNow - startedAt;
                    if (remaining < TimeSpan.FromSeconds(1)) remaining = TimeSpan.FromSeconds(1);
                };
                MouseLeave += delegate
                {
                    if (timer.IsEnabled) return;
                    timer.Interval = remaining;
                    startedAt = DateTime.UtcNow;
                    timer.Start();
                };
            }
            timer.Tick += delegate { Close(); };
            Closed += delegate { timer.Stop(); };
        }
    }
}
