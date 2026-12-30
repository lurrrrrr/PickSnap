using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ScreenLine
{
    internal sealed class TrayPanel : ContextMenu
    {
        static readonly ResourceDictionary styles = (ResourceDictionary)XamlReader.Parse(LightTheme.Sheet(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Action' TargetType='Button'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#283343'/>
    <Setter Property='Height' Value='30'/><Setter Property='Padding' Value='10,0'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='Surface' Background='{TemplateBinding Background}' CornerRadius='7' BorderBrush='Transparent' BorderThickness='1'>
        <ContentPresenter Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='Tag' Value='primary'><Setter Property='Background' Value='#EEF4FB'/><Setter Property='Foreground' Value='#2E5F9E'/></Trigger>
        <Trigger Property='Tag' Value='keyboard'><Setter TargetName='Surface' Property='BorderBrush' Value='#6B94CA'/></Trigger>
        <Trigger Property='Tag' Value='open'><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/></Trigger>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='primary'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#E2ECF8'/></MultiTrigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='Surface' Property='Background' Value='#E2E7EE'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>"));

        internal readonly Button VisibilityButton, CaptureButton, BasketButton, TextButton, SettingsButton, ExitButton, AddButton;
        internal readonly CheckBox PicturesSwitch, TextSwitch;
        readonly TextBlock toggleShortcut = new TextBlock(), captureShortcut = new TextBlock();
        readonly Border toggleBadge, captureBadge;
        internal TrayPanel()
        {
            Width = 236; FocusVisualStyle = null; FontFamily = LightTheme.UiFont; FontSize = 13;
            Foreground = LightTheme.Brush("#283343"); HasDropShadow = false; SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); LightTheme.SoftwareRenderMenu(this);
            var panel = new StackPanel { Margin = new Thickness(5) };
            KeyboardNavigation.SetTabNavigation(panel, KeyboardNavigationMode.Cycle);
            var heading = new Grid { Height = 32, Margin = new Thickness(10, 1, 10, 2) };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var iconSource = LightTheme.AppIcon();
            if (iconSource != null)
            {
                var iconImg = new Image { Source = iconSource, Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);
                brand.Children.Add(iconImg);
            }
            brand.Children.Add(new TextBlock { Text = "PickSnap", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = LightTheme.Brush("#1F2937"), VerticalAlignment = VerticalAlignment.Center });
            heading.Children.Add(brand);
            var versionPill = new Border
            {
                Background = LightTheme.Brush("#F2F5F9"), BorderBrush = LightTheme.Brush("#E6E9EF"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1.5, 6, 1.5),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "v" + AppUpdates.CurrentVersion, FontSize = 10.5, Foreground = LightTheme.Brush("#667487") }
            };
            heading.Children.Add(versionPill);
            panel.Children.Add(heading); panel.Children.Add(Divider());
            VisibilityButton = Action("显示绳子", "show", toggleShortcut, out toggleBadge); panel.Children.Add(VisibilityButton);
            BasketButton = Action("图片篮子", "basket"); panel.Children.Add(BasketButton);
            TextButton = Action("文字信封", "envelope"); panel.Children.Add(TextButton);
            panel.Children.Add(Divider());
            AddButton = Action("添加图片", "add"); panel.Children.Add(AddButton);
            CaptureButton = Action("区域截图", "capture", captureShortcut, out captureBadge); panel.Children.Add(CaptureButton);
            panel.Children.Add(Divider());
            PicturesSwitch = CollectionRow("收集图片", "picture"); TextSwitch = CollectionRow("收集文字", "envelope");
            panel.Children.Add((Border)PicturesSwitch.Tag); panel.Children.Add((Border)TextSwitch.Tag); panel.Children.Add(Divider());
            SettingsButton = Action("设置", "settings"); panel.Children.Add(SettingsButton);
            ExitButton = Action("退出", "exit"); panel.Children.Add(ExitButton);
            var surface = new FrameworkElementFactory(typeof(Border));
            surface.SetValue(Border.MarginProperty, new Thickness(12)); surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            surface.SetValue(Border.BackgroundProperty, LightTheme.Brush("#FFFFFF")); surface.SetValue(Border.BorderBrushProperty, LightTheme.Brush("#E6E9EF")); surface.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            surface.SetValue(Border.EffectProperty, new System.Windows.Media.Effects.DropShadowEffect { Color = LightTheme.ShadowColor, BlurRadius = 18, ShadowDepth = 4, Opacity = LightTheme.Dark ? .3 : .14 });
            var content = new FrameworkElementFactory(typeof(ContentPresenter)); Items.Add(panel);
            content.SetBinding(ContentPresenter.ContentProperty, new Binding("Items[0]") { RelativeSource = RelativeSource.TemplatedParent }); surface.AppendChild(content);
            Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = surface };
            Opened += delegate { ClearKeyboardFocus(); VisibilityButton.Focus(); Opacity = 0; BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(.12))); };
            new MenuDismissal(this, null, Close);
            PreviewMouseMove += delegate { ClearKeyboardFocus(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Escape) { Close(); args.Handled = true; return; }
                Dispatcher.BeginInvoke(new Action(delegate { foreach (var button in ActionButtons()) button.Tag = button.IsKeyboardFocused ? "keyboard" : null; }));
            };
        }
        Button[] ActionButtons() { return new[] { VisibilityButton, CaptureButton, BasketButton, TextButton, SettingsButton, ExitButton, AddButton }; }
        void ClearKeyboardFocus() { foreach (var button in ActionButtons()) if ((string)button.Tag == "keyboard") button.Tag = null; }
        internal void OnAction(Button button, Action action) { button.Click += delegate { Close(); action(); }; }
        internal void SetShortcuts(string toggle, string capture)
        {
            toggleShortcut.Text = toggle; captureShortcut.Text = capture;
            toggleShortcut.ToolTip = toggle; captureShortcut.ToolTip = capture;
            if (toggleBadge != null) toggleBadge.Visibility = string.IsNullOrWhiteSpace(toggle) ? Visibility.Collapsed : Visibility.Visible;
            if (captureBadge != null) captureBadge.Visibility = string.IsNullOrWhiteSpace(capture) ? Visibility.Collapsed : Visibility.Visible;
            AutomationProperties.SetHelpText(VisibilityButton, toggle); AutomationProperties.SetHelpText(CaptureButton, capture);
        }
        internal void SyncCollection(bool pictures, bool text) { PicturesSwitch.IsChecked = pictures; TextSwitch.IsChecked = text; }
        internal void OnCollectionToggle(CheckBox box, Func<bool> read, Action<bool> change)
        {
            box.IsChecked = read();
            box.Click += delegate { try { change(box.IsChecked == true); } catch (Exception error) { box.IsChecked = read(); MessageBox.Show(error.Message, "PickSnap"); } };
        }
        static CheckBox CollectionRow(string title, string icon)
        {
            var box = new SwitchBox { Style = LightTheme.SwitchStyle, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            AutomationProperties.SetName(box, title);
            var label = new Grid { Margin = new Thickness(10, 0, 4, 0) }; label.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); label.ColumnDefinitions.Add(new ColumnDefinition()); label.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            label.Children.Add(LightTheme.Icon(icon, 16)); var text = new TextBlock { Text = title, LineHeight = 18, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(text, 1); label.Children.Add(text); Grid.SetColumn(box, 2); label.Children.Add(box);
            var host = new Border { Height = 30, CornerRadius = new CornerRadius(7), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = label };
            host.MouseEnter += delegate { host.Background = LightTheme.Brush("#EFF2F6"); };
            host.MouseLeave += delegate { host.Background = Brushes.Transparent; };
            host.MouseLeftButtonUp += delegate { if (box.IsMouseOver) return; box.IsChecked = box.IsChecked != true; box.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
            box.Tag = host; return box;
        }
        internal void SetVisibility(bool shown) { ((TextBlock)((Grid)VisibilityButton.Content).Children[1]).Text = shown ? "收起绳子" : "显示绳子"; AutomationProperties.SetName(VisibilityButton, shown ? "收起绳子" : "显示绳子"); }
        internal void Close() { IsOpen = false; }
        static Button Action(string title, string icon)
        {
            Border unused;
            return Action(title, icon, null, out unused);
        }
        static Button Action(string title, string icon, TextBlock shortcut, out Border badge)
        {
            badge = null;
            var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(LightTheme.Icon(icon, 16));
            var label = new TextBlock { Text = title, LineHeight = 18, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(label, 1); grid.Children.Add(label);
            if (shortcut != null)
            {
                shortcut.FontSize = 10.5; shortcut.Foreground = LightTheme.Brush("#667487");
                shortcut.MaxWidth = 84; shortcut.TextTrimming = TextTrimming.CharacterEllipsis;
                shortcut.VerticalAlignment = VerticalAlignment.Center;
                badge = new Border
                {
                    Background = LightTheme.Brush("#F2F5F9"), BorderBrush = LightTheme.Brush("#E2E7EF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Child = shortcut
                };
                Grid.SetColumn(badge, 2); grid.Children.Add(badge);
            }
            var button = new Button { Content = grid, Style = (Style)styles["Action"], Height = 30 };
            AutomationProperties.SetName(button, title); return button;
        }

        static Border Divider() { return new Border { Height = 1, Background = LightTheme.Brush("#E6E9EF"), Margin = new Thickness(10, 4, 10, 4) }; }
    }
}
