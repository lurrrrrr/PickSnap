using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ScreenLine
{
    internal sealed class OcrOutcome
    {
        public string Text;
        public int LineCount;
        public string Error;
        public bool Unsupported;
    }

    internal static class TextOcr
    {
        static MethodInfo asTaskGeneric;
        static readonly Regex cjkInnerSpace = new Regex(@"(?<=[\u4e00-\u9fff\u3400-\u4dbf\u3000-\u303f\uff00-\uffef])[^\S\r\n]+(?=[\u4e00-\u9fff\u3400-\u4dbf\u3000-\u303f\uff00-\uffef])", RegexOptions.Compiled);
        static readonly Regex beforeCjkPunct = new Regex(@"[^\S\r\n]+(?=[，。！？、；：）》】」』])", RegexOptions.Compiled);
        static readonly Regex afterCjkOpen = new Regex(@"(?<=[（《【「『])[^\S\r\n]+", RegexOptions.Compiled);
        static readonly Regex invisibleChars = new Regex(@"[\u200B-\u200D\uFEFF\u00AD]", RegexOptions.Compiled);

        public static Task<OcrOutcome> RecognizeAsync(string imagePath, CancellationToken token = default(CancellationToken))
        {
            return Task.Run(() => RecognizeSync(imagePath, null, token), token);
        }

        public static Task<OcrOutcome> RecognizeBytesAsync(byte[] imageBytes, CancellationToken token = default(CancellationToken))
        {
            return Task.Run(() => RecognizeSync(null, imageBytes, token), token);
        }

        internal static string CleanLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return "";
            string cleaned = invisibleChars.Replace(line, "").Trim();
            cleaned = cjkInnerSpace.Replace(cleaned, "");
            cleaned = beforeCjkPunct.Replace(cleaned, "");
            cleaned = afterCjkOpen.Replace(cleaned, "");
            return cleaned;
        }

        static OcrOutcome RecognizeSync(string imagePath, byte[] rawBytes, CancellationToken token)
        {
            try
            {
                if (token.IsCancellationRequested) return new OcrOutcome { Error = "已取消识别" };
                if (rawBytes == null && (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath)))
                    return new OcrOutcome { Error = "找不到要识别的图片文件" };

                Type ocrType = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media.Ocr, ContentType=WindowsRuntime");
                Type ocrResultType = Type.GetType("Windows.Media.Ocr.OcrResult, Windows.Media.Ocr, ContentType=WindowsRuntime");
                Type decoderType = Type.GetType("Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics.Imaging, ContentType=WindowsRuntime");
                Type softBmpType = Type.GetType("Windows.Graphics.Imaging.SoftwareBitmap, Windows.Graphics.Imaging, ContentType=WindowsRuntime");
                Type streamType = Type.GetType("Windows.Storage.Streams.InMemoryRandomAccessStream, Windows.Storage.Streams, ContentType=WindowsRuntime");
                Type writerType = Type.GetType("Windows.Storage.Streams.DataWriter, Windows.Storage.Streams, ContentType=WindowsRuntime");
                if (ocrType == null || ocrResultType == null || decoderType == null || softBmpType == null || streamType == null || writerType == null)
                    return new OcrOutcome { Unsupported = true, Error = "当前系统不支持 Windows 内置文字识别" };

                object engine = ocrType.GetMethod("TryCreateFromUserProfileLanguages", Type.EmptyTypes).Invoke(null, null);
                if (engine == null)
                {
                    var langs = ocrType.GetProperty("AvailableRecognizerLanguages").GetValue(null, null) as IEnumerable;
                    if (langs != null)
                    {
                        foreach (object lang in langs)
                        {
                            MethodInfo tryLang = ocrType.GetMethod("TryCreateFromLanguage");
                            if (tryLang != null) engine = tryLang.Invoke(null, new[] { lang });
                            if (engine != null) break;
                        }
                    }
                }
                if (engine == null)
                    return new OcrOutcome { Unsupported = true, Error = "未找到可用的系统识别语言包，可在 Windows 设置 → 时间和语言中添加语言后重试" };

                uint maxDim = 4096;
                PropertyInfo maxDimProp = ocrType.GetProperty("MaxImageDimension");
                if (maxDimProp != null)
                {
                    object val = maxDimProp.GetValue(null, null);
                    if (val is uint && (uint)val > 0) maxDim = (uint)val;
                }

                byte[] bytes = rawBytes != null ? ClampImageBytes(rawBytes, (int)maxDim) : ReadImageBytes(imagePath, (int)maxDim);
                if (token.IsCancellationRequested) return new OcrOutcome { Error = "已取消识别" };
                object winStream = null;
                object softwareBmp = null;
                try
                {
                    winStream = Activator.CreateInstance(streamType);
                    object writer = Activator.CreateInstance(writerType, new[] { winStream });
                    try
                    {
                        writerType.GetMethod("WriteBytes").Invoke(writer, new object[] { bytes });
                        AwaitWinRT(writerType.GetMethod("StoreAsync").Invoke(writer, null), typeof(uint));
                        AwaitWinRT(writerType.GetMethod("FlushAsync").Invoke(writer, null), typeof(bool));
                        writerType.GetMethod("DetachStream").Invoke(writer, null);
                    }
                    finally
                    {
                        var disp = writer as IDisposable;
                        if (disp != null) disp.Dispose();
                    }
                    streamType.GetMethod("Seek").Invoke(winStream, new object[] { (ulong)0 });
                    if (token.IsCancellationRequested) return new OcrOutcome { Error = "已取消识别" };
                    object decoder = AwaitWinRT(decoderType.GetMethod("CreateAsync", new[] { streamType.GetInterfaces().First(i => i.Name == "IRandomAccessStream") }).Invoke(null, new[] { winStream }), decoderType);
                    softwareBmp = AwaitWinRT(decoderType.GetMethod("GetSoftwareBitmapAsync", Type.EmptyTypes).Invoke(decoder, null), softBmpType);
                    if (token.IsCancellationRequested) return new OcrOutcome { Error = "已取消识别" };
                    object result = AwaitWinRT(ocrType.GetMethod("RecognizeAsync").Invoke(engine, new[] { softwareBmp }), ocrResultType);

                    var linesEnum = ocrResultType.GetProperty("Lines").GetValue(result, null) as IEnumerable;
                    var lines = new System.Collections.Generic.List<string>();
                    if (linesEnum != null)
                    {
                        foreach (object line in linesEnum)
                        {
                            PropertyInfo textProp = line.GetType().GetProperty("Text");
                            string raw = textProp != null ? textProp.GetValue(line, null) as string : null;
                            string cleaned = CleanLine(raw);
                            if (cleaned.Length > 0) lines.Add(cleaned);
                        }
                    }
                    if (lines.Count == 0)
                    {
                        string fallback = CleanLine(ocrResultType.GetProperty("Text").GetValue(result, null) as string);
                        if (fallback.Length > 0) lines.Add(fallback);
                    }
                    return new OcrOutcome { Text = string.Join(Environment.NewLine, lines), LineCount = lines.Count };
                }
                finally
                {
                    var d1 = softwareBmp as IDisposable; if (d1 != null) d1.Dispose();
                    var d2 = winStream as IDisposable; if (d2 != null) d2.Dispose();
                }
            }
            catch (Exception error)
            {
                Exception inner = error is TargetInvocationException && error.InnerException != null ? error.InnerException : error;
                return new OcrOutcome { Error = "文字识别失败：" + inner.Message };
            }
        }

        static byte[] ReadImageBytes(string path, int maxDimension)
        {
            byte[] raw;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                raw = ms.ToArray();
            }
            return ClampImageBytes(raw, maxDimension);
        }

        static byte[] ClampImageBytes(byte[] raw, int maxDimension)
        {
            // 超出系统 OCR 尺寸上限时按比例缩放到上限以内，正常尺寸直接传原图无损识别。
            try
            {
                using (var ms = new MemoryStream(raw))
                using (var img = System.Drawing.Image.FromStream(ms, false, false))
                {
                    if (img.Width <= maxDimension && img.Height <= maxDimension) return raw;
                    double scale = Math.Min((double)maxDimension / img.Width, (double)maxDimension / img.Height);
                    int w = Math.Max(1, (int)Math.Round(img.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(img.Height * scale));
                    using (var resized = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(resized))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.DrawImage(img, 0, 0, w, h);
                        }
                        using (var outMs = new MemoryStream())
                        {
                            resized.Save(outMs, ImageFormat.Png);
                            return outMs.ToArray();
                        }
                    }
                }
            }
            catch { return raw; }
        }

        static object AwaitWinRT(object asyncOp, Type resultType)
        {
            if (asTaskGeneric == null)
            {
                Assembly rtAsm = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                Type ext = rtAsm.GetType("System.WindowsRuntimeSystemExtensions");
                asTaskGeneric = ext.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .First(m => m.Name == "AsTask" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            }
            var task = (Task)asTaskGeneric.MakeGenericMethod(resultType).Invoke(null, new[] { asyncOp });
            task.GetAwaiter().GetResult();
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
    }

    internal sealed class OcrResultWindow : Window
    {
        readonly StateStore store;
        readonly Action<string> saveToEnvelope;
        internal readonly TextBox ResultBox;
        readonly TextBlock statusText;
        readonly TextBlock emptyHint;
        readonly Button copyButton;
        readonly Button envelopeButton;
        readonly Button retryButton;
        readonly Border emptyCard;
        readonly DispatcherTimer resetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly DispatcherTimer summaryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        CancellationTokenSource ocrCancellation = new CancellationTokenSource();
        internal readonly string SourcePath;
        internal readonly bool FromFile;
        internal bool CanRetry { get; private set; }
        internal bool HasUserEdits { get { return recognizedText != null && !string.Equals(ResultBox.Text ?? "", recognizedText, StringComparison.Ordinal); } }
        readonly byte[] sourceBytes;
        string recognizedText;
        string savedEnvelopeText;
        bool closed;

        public OcrResultWindow(string imagePath, StateStore store, Action<string> saveToEnvelope, Window owner = null, byte[] imageBytes = null)
        {
            SourcePath = imagePath;
            sourceBytes = imageBytes;
            FromFile = imageBytes == null;
            this.store = store;
            this.saveToEnvelope = saveToEnvelope;
            if (owner != null && owner.IsLoaded) Owner = owner;
            Title = "识别文字 · PickSnap";
            AutomationProperties.SetAutomationId(this, "OcrResultWindow");
            Width = 540;
            Height = 420;
            MinWidth = 400;
            MinHeight = 300;
            var screen = WindowsNative.ScreenAtPointer();
            double scale = WindowsNative.MonitorScale(screen);
            Width = Math.Min(Width, screen.WorkingArea.Width / scale - 32);
            Height = Math.Min(Height, screen.WorkingArea.Height / scale - 32);
            if (owner != null && owner.IsLoaded) WindowStartupLocation = WindowStartupLocation.CenterOwner;
            else LightTheme.CenterOnPointerScreen(this);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = true;
            Topmost = true;
            Deactivated += delegate { Topmost = false; };
            FontFamily = LightTheme.UiFont;
            LightTheme.Polish(this);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new Grid { Margin = new Thickness(22, 18, 18, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "识别文字",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = LightTheme.Brush("#1F2937")
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = System.IO.Path.GetFileName(imagePath),
                FontSize = 11.5,
                Foreground = LightTheme.Brush("#667085"),
                Margin = new Thickness(0, 3, 12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = System.IO.Path.GetFileName(imagePath)
            });
            header.Children.Add(titleStack);
            var close = LightTheme.Button("", Close, "quiet");
            close.Content = LightTheme.CloseIcon();
            close.Width = close.Height = 28;
            close.MinWidth = 0;
            close.Padding = new Thickness(0);
            close.VerticalAlignment = VerticalAlignment.Top;
            AutomationProperties.SetName(close, "关闭");
            Grid.SetColumn(close, 1);
            header.Children.Add(close);
            root.Children.Add(header);

            var bodyHost = new Grid { Margin = new Thickness(22, 0, 22, 16) };
            ResultBox = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(16, 13, 16, 13),
                FontSize = 13.5,
                Background = LightTheme.Brush("#F9FAFB"),
                Foreground = LightTheme.Brush("#1F242D"),
                BorderBrush = LightTheme.Brush("#ECEEF2"),
                Style = LightTheme.FieldStyle,
                UndoLimit = 64,
                UseLayoutRounding = false,
                SnapsToDevicePixels = false,
                Visibility = Visibility.Collapsed
            };
            ResultBox.GotKeyboardFocus += delegate { ResultBox.Background = LightTheme.Brush("#FFFFFF"); };
            ResultBox.LostKeyboardFocus += delegate { ResultBox.Background = LightTheme.Brush("#F9FAFB"); };
            ResultBox.SpellCheck.IsEnabled = false;
            TextOptions.SetTextFormattingMode(ResultBox, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(ResultBox, TextRenderingMode.Grayscale);
            AutomationProperties.SetName(ResultBox, "识别出的文字内容");
            ResultBox.TextChanged += delegate { summaryTimer.Stop(); summaryTimer.Start(); };
            summaryTimer.Tick += delegate { summaryTimer.Stop(); if (!closed) UpdateSummary(); };
            emptyHint = new TextBlock
            {
                Text = "正在识别图片中的文字…",
                FontSize = 13,
                Foreground = LightTheme.Brush("#65717F"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24)
            };
            emptyCard = new Border
            {
                Background = LightTheme.Brush("#F7F8FA"),
                BorderBrush = LightTheme.Brush("#E6E8EE"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Child = emptyHint
            };
            bodyHost.Children.Add(emptyCard);
            bodyHost.Children.Add(ResultBox);
            Grid.SetRow(bodyHost, 1);
            root.Children.Add(bodyHost);

            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusText = new TextBlock
            {
                Text = "使用系统内置离线识别",
                FontSize = 12,
                Foreground = LightTheme.Brush("#667085"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 10, 0)
            };
            footer.Children.Add(statusText);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            retryButton = LightTheme.Button("重新识别", RetryRecognize);
            retryButton.Margin = new Thickness(0, 0, 8, 0);
            retryButton.Visibility = Visibility.Collapsed;
            envelopeButton = LightTheme.Button("存入文字信封", SaveToEnvelope);
            envelopeButton.IsEnabled = false;
            copyButton = LightTheme.Button("复制全部", CopyAll, "primary");
            copyButton.Margin = new Thickness(8, 0, 0, 0);
            copyButton.IsEnabled = false;
            actions.Children.Add(retryButton);
            actions.Children.Add(envelopeButton);
            actions.Children.Add(copyButton);
            Grid.SetColumn(actions, 1);
            footer.Children.Add(actions);
            var footerBar = new Border
            {
                Background = LightTheme.Brush("#F9FAFC"),
                BorderBrush = LightTheme.Brush("#E6E8EE"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 11, 11),
                Padding = new Thickness(22, 12, 22, 12),
                Child = footer
            };
            Grid.SetRow(footerBar, 2);
            root.Children.Add(footerBar);

            // 将阴影放在独立背景层，避免在 TextBox 连续输入/删除时反复触发整窗 DropShadowEffect 重绘导致闪顿。
            var cardHost = new Grid { Margin = new Thickness(16) };
            var shadowLayer = new Border
            {
                Background = LightTheme.Brush("#FFFFFF"),
                CornerRadius = new CornerRadius(12),
                IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = System.Windows.Media.Color.FromRgb(0x24, 0x34, 0x47), BlurRadius = 26, ShadowDepth = 6, Opacity = LightTheme.Dark ? 0.45 : 0.16 }
            };
            var cardBody = new Border
            {
                Background = LightTheme.Brush("#FFFFFF"),
                BorderBrush = LightTheme.Brush("#E6E8EE"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(0),
                Child = root
            };
            cardHost.Children.Add(shadowLayer);
            cardHost.Children.Add(cardBody);
            Content = cardHost;
            LightTheme.EnableDrag(this);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            resetTimer.Tick += delegate
            {
                resetTimer.Stop();
                if (!closed) copyButton.Content = "复制全部";
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C && ResultBox.SelectionLength == 0 && copyButton.IsEnabled)
                {
                    e.Handled = true;
                    CopyAll();
                }
            };
            Closed += delegate { closed = true; ocrCancellation.Cancel(); ocrCancellation.Dispose(); resetTimer.Stop(); summaryTimer.Stop(); };
            Loaded += delegate { BeginRecognize(); };
        }

        void RetryRecognize()
        {
            if (closed) return;
            ocrCancellation.Cancel();
            ocrCancellation.Dispose();
            ocrCancellation = new CancellationTokenSource();
            BeginRecognize();
        }

        async void BeginRecognize()
        {
            CanRetry = false;
            retryButton.Visibility = Visibility.Collapsed;
            ResultBox.Visibility = Visibility.Collapsed;
            emptyCard.Visibility = Visibility.Visible;
            emptyHint.Text = "正在识别图片中的文字…";
            emptyHint.Foreground = LightTheme.Brush("#65717F");
            statusText.Text = "使用系统内置离线识别";
            var token = ocrCancellation.Token;
            OcrOutcome outcome;
            try
            {
                outcome = sourceBytes != null
                    ? await TextOcr.RecognizeBytesAsync(sourceBytes, token)
                    : await TextOcr.RecognizeAsync(SourcePath, token);
            }
            catch (OperationCanceledException) { return; }
            if (closed || token.IsCancellationRequested) return;
            if (!string.IsNullOrEmpty(outcome.Error))
            {
                emptyHint.Text = outcome.Error;
                emptyHint.Foreground = LightTheme.Brush(outcome.Unsupported ? "#65717F" : "#BB514E");
                statusText.Text = outcome.Unsupported ? "未检测到系统 OCR 语言包" : "识别未完成";
                CanRetry = !outcome.Unsupported;
                retryButton.Visibility = CanRetry ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            if (string.IsNullOrWhiteSpace(outcome.Text))
            {
                emptyHint.Text = "未在图片中识别到文字";
                statusText.Text = "0 字符";
                CanRetry = true;
                retryButton.Visibility = Visibility.Visible;
                return;
            }
            emptyCard.Visibility = Visibility.Collapsed;
            recognizedText = outcome.Text;
            ResultBox.Text = outcome.Text;
            ResultBox.Visibility = Visibility.Visible;
            ResultBox.Focus();
            ResultBox.Select(0, 0);
            UpdateSummary();
        }

        void UpdateSummary()
        {
            string text = ResultBox.Text ?? "";
            bool hasText = !string.IsNullOrWhiteSpace(text);
            bool alreadySaved = hasText && string.Equals(text, savedEnvelopeText, StringComparison.Ordinal);
            if (copyButton.IsEnabled != hasText) copyButton.IsEnabled = hasText;
            string envLabel = alreadySaved ? "\u2713 已存入信封" : "存入文字信封";
            if (!Equals(envelopeButton.Content, envLabel)) envelopeButton.Content = envLabel;
            bool canSave = hasText && !alreadySaved && saveToEnvelope != null;
            if (envelopeButton.IsEnabled != canSave) envelopeButton.IsEnabled = canSave;
            if (!hasText) { statusText.Text = "0 字符"; return; }
            int lines = 1;
            for (int i = 0; i < text.Length; i++) if (text[i] == '\n') lines++;
            statusText.Text = text.Length + " 字符 · " + lines + " 行 · 可编辑或框选复制";
        }

        async void CopyAll()
        {
            string text = ResultBox.Text;
            if (string.IsNullOrWhiteSpace(text)) return;
            copyButton.IsEnabled = false;
            try
            {
                var data = new DataObject();
                data.SetText(text);
                data.SetData(ClipboardRules.OwnFormat, "1");
                await WindowsClipboard.Write(data);
                if (closed) return;
                copyButton.Content = "已复制";
                resetTimer.Stop();
                resetTimer.Start();
            }
            catch (Exception error)
            {
                if (store != null) store.Log(error);
                copyButton.Content = "复制失败";
            }
            finally { copyButton.IsEnabled = !string.IsNullOrWhiteSpace(ResultBox.Text); }
        }

        void SaveToEnvelope()
        {
            string text = ResultBox.Text;
            if (string.IsNullOrWhiteSpace(text) || saveToEnvelope == null) return;
            if (string.Equals(text, savedEnvelopeText, StringComparison.Ordinal)) return;
            try
            {
                saveToEnvelope(text);
                savedEnvelopeText = text;
                envelopeButton.Content = "\u2713 已存入信封";
                envelopeButton.IsEnabled = false;
            }
            catch (Exception error)
            {
                if (store != null) store.Log(error);
                envelopeButton.Content = "存入失败";
            }
        }
    }
}
