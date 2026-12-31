using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace ScreenLine
{
    // 长文案或运行时改变的按钮文字，不能被调用处遗留的固定宽度截断；
    // 同时对纯文字按钮做 1px 光学垂直微调，修正微软雅黑默认行高偏下的视觉问题。
    internal sealed class ActionButton : Button
    {
        static readonly DataTemplate centeredTextTemplate = BuildCenteredTextTemplate();
        bool fitting;
        double explicitMinWidth = double.NaN;
        double explicitMinHeight = double.NaN;

        static DataTemplate BuildCenteredTextTemplate()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding());
            text.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
            text.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            text.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            text.SetValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
            text.SetValue(TextBlock.PaddingProperty, new Thickness(0, 0, 0, 1));
            return new DataTemplate { VisualTree = text };
        }

        protected override void OnContentChanged(object oldContent, object newContent)
        {
            base.OnContentChanged(oldContent, newContent);
            string label = newContent as string;
            if (!string.IsNullOrEmpty(label))
            {
                if (ContentTemplate == null) ContentTemplate = centeredTextTemplate;
            }
            else if (ReferenceEquals(ContentTemplate, centeredTextTemplate))
            {
                ContentTemplate = null;
            }
            FitText();
        }
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (!fitting && e.Property == MinWidthProperty)
            {
                object local = ReadLocalValue(MinWidthProperty);
                explicitMinWidth = local != DependencyProperty.UnsetValue && local is double ? (double)local : double.NaN;
                return;
            }
            if (!fitting && e.Property == MinHeightProperty)
            {
                object local = ReadLocalValue(MinHeightProperty);
                explicitMinHeight = local != DependencyProperty.UnsetValue && local is double ? (double)local : double.NaN;
                return;
            }
            if (e.Property == FontSizeProperty || e.Property == FontFamilyProperty || e.Property == FontWeightProperty
                || e.Property == FontStyleProperty || e.Property == FontStretchProperty || e.Property == PaddingProperty
                || e.Property == BorderThicknessProperty || e.Property == ForegroundProperty || e.Property == StyleProperty) FitText();
        }
        double StyleBaseline(DependencyProperty property)
        {
            for (Style s = Style; s != null; s = s.BasedOn)
                foreach (SetterBase entry in s.Setters)
                {
                    var setter = entry as Setter;
                    if (setter != null && setter.Property == property && setter.Value is double) return (double)setter.Value;
                }
            return 0;
        }
        void ApplyMin(DependencyProperty property, double explicitValue, double styleValue, double needed)
        {
            double baseline = double.IsNaN(explicitValue) ? styleValue : explicitValue;
            if (needed > baseline)
                SetCurrentValue(property, needed);
            else if (double.IsNaN(explicitValue))
                ClearValue(property);
            else
                SetCurrentValue(property, explicitValue);
        }
        void FitText()
        {
            if (fitting) return;
            fitting = true;
            try
            {
                double styleWidth = StyleBaseline(MinWidthProperty);
                double styleHeight = StyleBaseline(MinHeightProperty);
                var label = Content as string;
                if (!string.IsNullOrEmpty(label) && Foreground != null)
                {
                    var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection,
                        new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    double width = Math.Ceiling(text.WidthIncludingTrailingWhitespace + Padding.Left + Padding.Right + BorderThickness.Left + BorderThickness.Right + 4);
                    ApplyMin(MinWidthProperty, explicitMinWidth, styleWidth, width);
                    double height = label.Length > 1
                        ? Math.Ceiling(text.Height + Padding.Top + Padding.Bottom + BorderThickness.Top + BorderThickness.Bottom + 3)
                        : 0;
                    ApplyMin(MinHeightProperty, explicitMinHeight, styleHeight, height);
                }
                else
                {
                    ApplyMin(MinWidthProperty, explicitMinWidth, styleWidth, 0);
                    ApplyMin(MinHeightProperty, explicitMinHeight, styleHeight, 0);
                }
            }
            finally { fitting = false; }
        }
    }
}
