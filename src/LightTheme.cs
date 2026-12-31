using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ScreenLine
{
    internal static class LightTheme
    {
        // 浅色值 → 深色值。所有界面颜色都经过 Brush() 生成，改配色只需要改这张表。
        static readonly Dictionary<string, string> darkMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "#FFFFFF", "#23262B" },
            { "#F0F3F7", "#2B2F36" }, { "#DFE6EE", "#3B434E" }, { "#D6E4F7", "#2C4258" },
            { "#F1F4F8", "#2B2F36" },
            { "#F0F2F5", "#33383F" },
            { "#E8EDF3", "#3A4048" },
            { "#E0E4EA", "#3A4048" },
            { "#DCE2EA", "#3A4048" },
            { "#E8EBEF", "#333940" }, { "#ECEFF3", "#333940" },
            { "#DCE5F1", "#2F3843" },
            { "#283343", "#E7EAF0" },
            { "#343D49", "#DDE2EA" },
            { "#536172", "#A6B0BC" },
            { "#65717F", "#8F99A6" },
            { "#8390A1", "#7C8794" },
            { "#2463AE", "#5B9BE0" },
            { "#1B5498", "#4A87C9" },
            { "#6E97CB", "#6FA8E3" },
            { "#B74E4A", "#E0807B" },
            { "#F4F7FB", "#33383F" },
            { "#EDF4FF", "#2C3A4C" },
            { "#E7EEF8", "#333A44" },
            { "#FFF0ED", "#46292A" },
            { "#EDF0F4", "#333940" },
            { "#647386", "#8A94A2" },
            { "#8BA4C4", "#5A6675" },
            { "#F5F7FA", "#2B2F36" },
            { "#5B6675", "#A6B0BC" },
            // 篮子底部「全选」两态按钮（白底描边 ↔ 实心蓝白字，悬停/按下整体转蓝）与摘要胶囊的深色映射（danger 系一并补齐）。
            { "#D5DDE6", "#4A525C" }, { "#E4EEFB", "#35414F" }, { "#7FA6D6", "#4E79AC" }, { "#1E549B", "#A8CDF5" },
            { "#CFE1F5", "#3A4A5C" }, { "#5E8EC4", "#4469A0" }, { "#17497F", "#4A87C9" }, { "#123D6B", "#3A6EA8" },
            { "#E8F1FB", "#2C3A4C" }, { "#5B7A9E", "#8FB4DE" },
            { "#FCF3E2", "#43382A" }, { "#8A6D35", "#C8A668" }, { "#9A6B1F", "#D9B36A" },
            { "#E4F2E8", "#2C3E31" }, { "#2E7D46", "#7CC48F" }, { "#5B6B7C", "#9AA6B3" },
            { "#FBE3E0", "#46292A" }, { "#A93E3A", "#E0807B" }, { "#E29C96", "#7A5450" },
            { "#F3B6AD", "#55302E" }, { "#CE5C53", "#8A5651" }, { "#8F2622", "#E8938E" },
            { "#EC9E93", "#6A3B37" }, { "#B84A41", "#9C605A" }, { "#771C18", "#D67F79" },
            { "#0F3054", "#24406A" }, { "#3070C2", "#4A87C9" }, { "#F8D3CE", "#462C2A" }, { "#F0AC9F", "#6A3B37" },
            // 「删除所选」可用态改为实心红（选中=深、禁用=浅与 primary 统一），悬停/按下/深色映射一并补齐。
            { "#B5433E", "#D97068" }, { "#C4574F", "#E0807B" }, { "#8C2E28", "#B04A42" }, { "#F2D3CF", "#EFC9C4" },
            // primary/danger 禁用态：浅色填充+灰调文字（不再是实色淡化），深色映射。
            { "#E3EDF8", "#2E3A47" }, { "#C9DBEF", "#3D4C5C" }, { "#88A6CB", "#7E9BC0" },
            { "#F9E2DF", "#462C2A" }, { "#ECC5C0", "#5C3B37" }, { "#D49A93", "#C98D85" },
            { "#5E6E85", "#A9B8CB" },
            // 托盘快捷格与开关、右键菜单红字、"已复制"徽标的深色补映射（此前漏配导致深色下发白）。
            { "#B8C2D0", "#4A525C" }, { "#D6DFEA", "#3F4750" }, { "#C4D1E0", "#4A525C" },
            { "#C8D4E2", "#434B55" }, { "#E5ECF5", "#3A4048" }, { "#BB514E", "#E0807B" },
            { "#20408E", "#A8CDF5" }, { "#DCE1E9", "#3A4048" },
            { "#185FA5", "#5B9BE0" }, { "#26394C", "#000000" }, { "#5B8A67", "#7CC48F" },
            { "#667487", "#8A94A2" }, { "#9CAABD", "#5A6675" }, { "#B8C0CC", "#4A525C" },
            { "#C3CCD8", "#4A525C" }, { "#CDD6E1", "#4A525C" }, { "#E5EAF1", "#3A4048" },
            { "#E9EEF4", "#3A4048" }, { "#F4F6F9", "#333940" },
            // 统一柔和雾蓝主色调 + 克制中性灰 + 暖木夹置顶色（浅色 → 深色映射，保证 WCAG >= 4.5 对比度）。
            { "#3B6EB5", "#4678BA" }, { "#315FA0", "#5285C7" }, { "#28508A", "#3965A1" },
            { "#2E5F9E", "#7EAEE6" }, { "#2B5694", "#8AB6EA" }, { "#6B94CA", "#6EA0DB" },
            { "#EEF4FB", "#233245" }, { "#E2ECF8", "#2B3F58" }, { "#D4E3F5", "#1D2A3B" },
            { "#C5D6EB", "#364D69" }, { "#98B5DA", "#45658C" }, { "#EFF5FC", "#223042" },
            { "#D4DBE4", "#3E4550" }, { "#EFF2F6", "#333A45" }, { "#B7C1CE", "#555F6E" }, { "#E2E7EE", "#272C34" },
            { "#F5F6F8", "#1B1E23" }, { "#E6E9EF", "#323740" }, { "#CFD7E3", "#464E5B" }, { "#FAFBFD", "#2A2F37" },
            { "#C14B47", "#E07E79" }, { "#B84743", "#9E4440" }, { "#C65652", "#AF4E49" },
            { "#FDF1F0", "#3F2627" }, { "#F8DFDC", "#4E2F30" },
            { "#FDFBF7", "#292622" }, { "#EAE1D3", "#423A2E" }, { "#FBF7F0", "#2F2B26" }, { "#DDD0BC", "#544A3B" },
            { "#C27A2C", "#DDA25C" }, { "#F7EFE2", "#3B3123" }, { "#F1E3CE", "#4A3D2C" },
            { "#F2F5F9", "#2C313A" }, { "#E2E7EF", "#3C434F" }, { "#5D6B7D", "#9AA6B5" },
            { "#F4F5F7", "#1B1E23" }, { "#E6E8EE", "#323740" }, { "#EFF1F5", "#2D323B" }, { "#667085", "#9AA6B5" },
            { "#DCE3EE", "#3B4350" }, { "#F2F6FC", "#222E3E" }, { "#B4C8E4", "#456286" },
            { "#FAFBFC", "#292E36" }, { "#D0D6E0", "#464E5B" }, { "#F7F8FA", "#1F2329" }, { "#F9FAFC", "#20242A" },
            { "#F9FAFB", "#1E2228" }, { "#ECEEF2", "#2E333B" }, { "#E9ECEF", "#2D323B" }, { "#EFF1F4", "#272B33" },
            { "#F2F4F7", "#2B3038" }, { "#F1F3F6", "#2B3038" }, { "#CBD2DC", "#4C5564" }, { "#BAC4D2", "#556070" },
            { "#7C8594", "#8D96A5" }, { "#9098A6", "#788190" }, { "#1F242D", "#ECEFF4" },
            // 旧色值兼容映射（确保所有未替换引用与组件在深色下协调）。
            { "#3574D4", "#4678BA" }, { "#2764C2", "#5285C7" }, { "#1E52A4", "#3965A1" },
            { "#E8EFF8", "#252D36" }, { "#D2DFEF", "#343D48" }, { "#8DA3BF", "#667B94" },
            { "#CFD7E2", "#3E4550" }, { "#2E3A4B", "#DCE2EA" },
            { "#EAEEF4", "#333A45" }, { "#AEB9C7", "#555F6E" }, { "#1B2430", "#FFFFFF" },
            { "#DCE3EC", "#272C34" }, { "#93A1B3", "#4B5463" },
            { "#F7F9FC", "#2B3038" }, { "#EDF1F6", "#323842" },
            { "#E8F1FD", "#233245" }, { "#A3C5EE", "#364D69" }, { "#1B559E", "#8AB6EA" },
            { "#D4E6FC", "#2B3F58" }, { "#6FA3E0", "#527EB2" }, { "#13427E", "#B0D4FB" },
            { "#BFD9FA", "#1D2A3B" }, { "#4B86CC", "#466E9E" }, { "#0E3363", "#7AB2EE" },
            { "#CBD5E1", "#475569" },
            { "#F7FAFE", "#263140" },
            // 文字信封面板辅助映射（浅色 → 深色）
            { "#F6F8FB", "#1B1E23" }, { "#EBEEF3", "#2F353D" },
            { "#F3F6FA", "#2A2F37" }, { "#E2E8F0", "#383F4B" },
            { "#E8EEF5", "#323740" }, { "#FCFDFE", "#2A2F37" },
            { "#C9D8EC", "#4B607A" }, { "#F7FAFF", "#253040" },
            { "#D4E3F6", "#384C66" }, { "#C5D0DF", "#536070" },
            { "#1F2937", "#E7EAF0" }, { "#8A96A6", "#818C9B" },
            { "#EAF2FD", "#233245" }, { "#CFE0F7", "#364D69" },
            { "#DCEBFC", "#2B3F58" }, { "#C8DFFA", "#1D2A3B" },
            { "#FBFCFE", "#24282E" },
        };

        static bool dark;

        // 深色模式下卡片、面板的底色与描边（半透明，叠在透明窗口上更自然）。
        public static bool Dark { get { return dark; } }

        public static void UseDark(bool value) { dark = value; }

        // 把设置里的 auto/light/dark 解析成实际配色。
        public static bool Resolve(string mode)
        {
            if (string.Equals(mode, "dark", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(mode, "light", StringComparison.OrdinalIgnoreCase)) return false;
            return SystemPrefersDark();
        }

        // 跟随 Windows 的「应用主题」设置：AppsUseLightTheme = 0 表示深色。
        public static bool SystemPrefersDark()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch { return false; }
        }

        // 供各处内联 XAML 模板调用：浅色原样返回，深色时把十六进制色值换成深色目录里的对应值。
        public static string Sheet(string xaml)
        {
            return dark ? Recolor(xaml) : xaml;
        }

        static string Recolor(string text)
        {
            return Regex.Replace(text, "#[0-9A-Fa-f]{6}", delegate(Match match)
            {
                string mapped;
                return darkMap.TryGetValue(match.Value, out mapped) ? mapped : match.Value;
            });
        }

        const string sheet = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Action' TargetType='Button'>
    <Setter Property='FontFamily' Value='Microsoft YaHei'/><Setter Property='FontSize' Value='13'/>
    <Setter Property='Foreground' Value='#2E3A4B'/><Setter Property='Background' Value='#FFFFFF'/>
    <Setter Property='BorderBrush' Value='#D4DBE4'/><Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='16,0'/><Setter Property='Height' Value='36'/><Setter Property='MinWidth' Value='96'/>
    <Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle'><Setter.Value><Style TargetType='Control'><Setter Property='Template'><Setter.Value><ControlTemplate><Border BorderBrush='#6B94CA' BorderThickness='1.5' CornerRadius='8' Margin='-1.5'/></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='Surface' CornerRadius='7' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
        <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' RecognizesAccessKey='True'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/><Setter TargetName='Surface' Property='BorderBrush' Value='#B7C1CE'/><Setter Property='Foreground' Value='#1B2430'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='Surface' Property='Background' Value='#E2E7EE'/><Setter TargetName='Surface' Property='BorderBrush' Value='#93A1B3'/><Setter Property='Foreground' Value='#1B2430'/></Trigger>
        <Trigger Property='Tag' Value='primary'><Setter Property='Background' Value='#3B6EB5'/><Setter Property='BorderBrush' Value='#3B6EB5'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='primary'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#315FA0'/><Setter TargetName='Surface' Property='BorderBrush' Value='#315FA0'/><Setter Property='Foreground' Value='White'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='primary'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsPressed' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#28508A'/><Setter TargetName='Surface' Property='BorderBrush' Value='#28508A'/><Setter Property='Foreground' Value='White'/></MultiTrigger>
        <Trigger Property='Tag' Value='danger'><Setter Property='Background' Value='#FFFFFF'/><Setter Property='BorderBrush' Value='#D4DBE4'/><Setter Property='Foreground' Value='#C14B47'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='danger'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#FDF1F0'/><Setter TargetName='Surface' Property='BorderBrush' Value='#C14B47'/><Setter Property='Foreground' Value='#C14B47'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='danger'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsPressed' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#F8DFDC'/><Setter TargetName='Surface' Property='BorderBrush' Value='#C14B47'/><Setter Property='Foreground' Value='#C14B47'/></MultiTrigger>
        <Trigger Property='Tag' Value='danger-primary'><Setter Property='Background' Value='#B84743'/><Setter Property='BorderBrush' Value='#B84743'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='danger-primary'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#C65652'/><Setter TargetName='Surface' Property='BorderBrush' Value='#C65652'/></MultiTrigger>
        <Trigger Property='Tag' Value='select'><Setter Property='Background' Value='#FFFFFF'/><Setter Property='BorderBrush' Value='#D4DBE4'/><Setter Property='Foreground' Value='#2E3A4B'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='select'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/><Setter TargetName='Surface' Property='BorderBrush' Value='#B7C1CE'/><Setter Property='Foreground' Value='#1B2430'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='select'/><Condition Property='IsPressed' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#E2E7EE'/><Setter TargetName='Surface' Property='BorderBrush' Value='#93A1B3'/><Setter Property='Foreground' Value='#1B2430'/></MultiTrigger>
        <Trigger Property='Tag' Value='select-on'><Setter Property='Background' Value='#3B6EB5'/><Setter Property='BorderBrush' Value='#3B6EB5'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='select-on'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#315FA0'/><Setter TargetName='Surface' Property='BorderBrush' Value='#315FA0'/><Setter Property='Foreground' Value='White'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='select-on'/><Condition Property='IsEnabled' Value='True'/><Condition Property='IsPressed' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#28508A'/><Setter TargetName='Surface' Property='BorderBrush' Value='#28508A'/><Setter Property='Foreground' Value='White'/></MultiTrigger>
        <Trigger Property='Tag' Value='quiet'><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='Background' Value='Transparent'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='quiet'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/><Setter TargetName='Surface' Property='BorderBrush' Value='Transparent'/></MultiTrigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Surface' Property='Opacity' Value='0.45'/><Setter Property='Cursor' Value='Arrow'/></Trigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='primary'/><Condition Property='IsEnabled' Value='False'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Opacity' Value='1'/><Setter TargetName='Surface' Property='Background' Value='#E8EFF8'/><Setter TargetName='Surface' Property='BorderBrush' Value='#D2DFEF'/><Setter Property='Foreground' Value='#8DA3BF'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='danger-primary'/><Condition Property='IsEnabled' Value='False'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Opacity' Value='1'/><Setter TargetName='Surface' Property='Background' Value='#F9E2DF'/><Setter TargetName='Surface' Property='BorderBrush' Value='#ECC5C0'/><Setter Property='Foreground' Value='#C14B47'/></MultiTrigger>
        <MultiTrigger><MultiTrigger.Conditions><Condition Property='Tag' Value='danger'/><Condition Property='IsEnabled' Value='False'/></MultiTrigger.Conditions><Setter TargetName='Surface' Property='Opacity' Value='1'/><Setter TargetName='Surface' Property='Background' Value='#F5F6F8'/><Setter TargetName='Surface' Property='BorderBrush' Value='#E6E9EF'/><Setter Property='Foreground' Value='#8390A1'/></MultiTrigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='LinkAction' TargetType='Button'>
    <Setter Property='FontFamily' Value='Microsoft YaHei'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Foreground' Value='#2E5F9E'/><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Height' Value='36'/><Setter Property='MinWidth' Value='0'/><Setter Property='Padding' Value='10,0'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='Surface' Background='{TemplateBinding Background}' CornerRadius='6'><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Background' Value='#EEF4FB'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Surface' Property='Background' Value='#E2ECF8'/></Trigger><Trigger Property='Tag' Value='danger'><Setter Property='Foreground' Value='#C14B47'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Selection' TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#343D49'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Padding' Value='8,0'/><Setter Property='MinHeight' Value='36'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <Grid Background='Transparent'><Grid.ColumnDefinitions><ColumnDefinition Width='20'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
        <Border x:Name='Box' Width='17' Height='17' CornerRadius='4' Background='#FFFFFF' BorderBrush='#B8C2D0' BorderThickness='1' VerticalAlignment='Center'/>
        <Path x:Name='Check' Data='M4,8.5 L7,11.5 L13,5.5' Width='17' Height='17' VerticalAlignment='Center' Stroke='White' StrokeThickness='1.7' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed'/>
        <ContentPresenter Grid.Column='1' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
      </Grid><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Box' Property='Background' Value='#3B6EB5'/><Setter TargetName='Box' Property='BorderBrush' Value='#3B6EB5'/><Setter TargetName='Check' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#3B6EB5'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='NavigationItem' TargetType='ListBoxItem'>
    <Setter Property='FocusVisualStyle'><Setter.Value><Style TargetType='Control'><Setter Property='Template'><Setter.Value><ControlTemplate><Border BorderBrush='#6B94CA' BorderThickness='1' CornerRadius='8'/></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>
    <Setter Property='Foreground' Value='#343D49'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Height' Value='48'/><Setter Property='Margin' Value='0,3'/><Setter Property='Padding' Value='12,0'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
      <Border x:Name='Surface' Background='Transparent' CornerRadius='8'>
        <Grid>
          <Border x:Name='Indicator' Width='3' Height='18' CornerRadius='1.5' Background='#3B6EB5' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='2,0,0,0' Visibility='Collapsed'/>
          <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Stretch' VerticalAlignment='Center'/>
        </Grid>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Background' Value='#EFF2F6'/></Trigger>
        <Trigger Property='IsSelected' Value='True'><Setter TargetName='Surface' Property='Background' Value='#EEF4FB'/><Setter TargetName='Indicator' Property='Visibility' Value='Visible'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Foreground' Value='#2B5694'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='Width' Value='44'/><Setter Property='Height' Value='28'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle'><Setter.Value><Style TargetType='Control'><Setter Property='Template'><Setter.Value><ControlTemplate><Border BorderBrush='#6B94CA' BorderThickness='1' CornerRadius='5' Margin='-1'/></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <Border x:Name='Focus' Background='Transparent' CornerRadius='14' BorderBrush='Transparent' BorderThickness='2'>
        <Border x:Name='Track' Width='36' Height='20' Background='#B8C2D0' CornerRadius='10'>
          <Ellipse x:Name='Thumb' Fill='White' Width='14' Height='14' HorizontalAlignment='Left' Margin='3,0,3,0'><Ellipse.RenderTransform><TranslateTransform x:Name='Slide'/></Ellipse.RenderTransform></Ellipse>
        </Border>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='#3B6EB5'/>
        </Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Field' TargetType='TextBox'><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei'/><Setter Property='FontSize' Value='13'/><Setter Property='Foreground' Value='#283343'/><Setter Property='Background' Value='#FFFFFF'/><Setter Property='BorderBrush' Value='#E6E8EE'/><Setter Property='BorderThickness' Value='1'/><Setter Property='Padding' Value='10,8'/>
    <Setter Property='SelectionBrush' Value='#CBD5E1'/><Setter Property='SelectionOpacity' Value='0.42'/><Setter Property='CaretBrush' Value='#283343'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
      <Border x:Name='Edge' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='9'><ScrollViewer x:Name='PART_ContentHost'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Edge' Property='BorderBrush' Value='#CBD2DC'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Choice' TargetType='ComboBox'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='#283343'/><Setter Property='Background' Value='#FFFFFF'/><Setter Property='BorderBrush' Value='#D4DBE4'/><Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei'/><Setter Property='FontSize' Value='13'/><Setter Property='Padding' Value='12,0'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='ItemContainerStyle'><Setter.Value><Style TargetType='ComboBoxItem'>
      <Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='#1F242D'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Padding' Value='10,8'/><Setter Property='Margin' Value='0,1'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='Row' Background='Transparent' CornerRadius='7' Padding='{TemplateBinding Padding}'>
          <Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Left'/>
            <Path x:Name='Check' Grid.Column='1' Data='M2,6.5 L5,9.5 L11,3' Stroke='#3B6EB5' StrokeThickness='1.75' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Width='13' Height='13' Stretch='Uniform' Margin='10,0,0,0' VerticalAlignment='Center' Visibility='Collapsed'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#F2F4F7'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='#F2F4F7'/><Setter Property='FontWeight' Value='SemiBold'/><Setter TargetName='Check' Property='Visibility' Value='Visible'/></Trigger>
          <MultiTrigger><MultiTrigger.Conditions><Condition Property='IsSelected' Value='True'/><Condition Property='IsHighlighted' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Row' Property='Background' Value='#E9ECEF'/></MultiTrigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
      <Grid><Border x:Name='Edge' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'/>
        <ContentPresenter Margin='12,0,30,0' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' IsHitTestVisible='False'/>
        <ToggleButton IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}' Focusable='False' Background='Transparent' Cursor='Hand'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'><Path Data='M1,1 L5,5 L9,1' Width='9' Height='5.5' Stretch='Uniform' Stroke='#7C8594' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>
        <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
          <Border Background='#FFFFFF' BorderBrush='#ECEEF2' BorderThickness='1' CornerRadius='10' MinWidth='{TemplateBinding ActualWidth}' Padding='5' Margin='8,6,8,12'>
            <Border.Effect><DropShadowEffect Color='#26394C' BlurRadius='18' ShadowDepth='4' Opacity='0.12'/></Border.Effect>
            <ScrollViewer MaxHeight='260' CanContentScroll='True'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
          </Border>
        </Popup>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Edge' Property='Background' Value='#FAFBFC'/><Setter TargetName='Edge' Property='BorderBrush' Value='#D0D6E0'/></Trigger>
        <Trigger Property='IsDropDownOpen' Value='True'><Setter TargetName='Edge' Property='BorderBrush' Value='#BAC4D2'/></Trigger>
        <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Edge' Property='BorderBrush' Value='#BAC4D2'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Scroll' TargetType='ScrollBar'>
    <Setter Property='MinWidth' Value='0'/><Setter Property='Width' Value='8'/><Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Grid Background='{TemplateBinding Background}'><Track x:Name='PART_Track' Orientation='{TemplateBinding Orientation}' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton x:Name='PageBefore' Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb x:Name='ScrollThumb' MinHeight='28'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='Grip' Background='#B8C2D0' Opacity='0.45' CornerRadius='2' Margin='2,3'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#8390A1'/><Setter TargetName='Grip' Property='Opacity' Value='0.85'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='Grip' Property='Background' Value='#65717F'/><Setter TargetName='Grip' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton x:Name='PageAfter' Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
      </Track></Grid>
      <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0'/></Trigger><Trigger Property='Orientation' Value='Horizontal'><Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/><Setter TargetName='PageBefore' Property='Command' Value='ScrollBar.PageLeftCommand'/><Setter TargetName='PageAfter' Property='Command' Value='ScrollBar.PageRightCommand'/><Setter TargetName='ScrollThumb' Property='MinHeight' Value='0'/><Setter TargetName='ScrollThumb' Property='MinWidth' Value='28'/><Setter TargetName='ScrollThumb' Property='Margin' Value='3,2'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='8'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Hint' TargetType='ToolTip'>
    <Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei'/><Setter Property='FontSize' Value='11.5'/><Setter Property='Foreground' Value='#536172'/>
    <Setter Property='MaxWidth' Value='300'/><Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
      <Border Background='#FFFFFF' BorderBrush='#E6E9EF' BorderThickness='1' CornerRadius='6' Padding='8,4' Margin='6'>
        <Border.Effect><DropShadowEffect BlurRadius='10' ShadowDepth='2' Opacity='0.10'/></Border.Effect>
        <TextBlock Text='{TemplateBinding Content}' TextWrapping='Wrap'/>
      </Border>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        static readonly ResourceDictionary lightStyles = (ResourceDictionary)XamlReader.Parse(sheet);
        static readonly ResourceDictionary darkStyles = (ResourceDictionary)XamlReader.Parse(Recolor(sheet)
            .Replace("Property='Background' Value='#5B9BE0'", "Property='Background' Value='#225995'")
            .Replace("Property='Background' Value='#4A87C9'", "Property='Background' Value='#2E639E'")
            .Replace("Property='Background' Value='#D97068'", "Property='Background' Value='#943F3A'")
            .Replace("Property='Background' Value='#E0807B'", "Property='Background' Value='#A44742'"));
        static ResourceDictionary styles { get { return dark ? darkStyles : lightStyles; } }

        public static Style ButtonStyle { get { return (Style)styles["Action"]; } }
        public static Style HintStyle { get { return (Style)styles["Hint"]; } }
        public static Style LinkStyle { get { return (Style)styles["LinkAction"]; } }
        public static Style SelectionStyle { get { return (Style)styles["Selection"]; } }
        internal static Viewbox Icon(string name, double size = 18)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new System.Windows.Shapes.Path { Data = LightMenu.IconGeometry(name), Stroke = Brush("#647386"), StrokeThickness = 1.65, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            return new Viewbox { Width = size, Height = size, Child = canvas, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        }
        public static Style NavigationItemStyle { get { return (Style)styles["NavigationItem"]; } }
        public static Style SwitchStyle { get { return (Style)styles["Switch"]; } }
        public static Style FieldStyle { get { return (Style)styles["Field"]; } }
        public static Style ChoiceStyle { get { return (Style)styles["Choice"]; } }
        // Windows 常用界面字体：西文 Segoe UI，中文明确回退到微软雅黑。
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI, Microsoft YaHei");
        // 按整像素排版配合 ClearType，让常规窗口中文笔画清晰饱满。
        public static void Polish(Window window)
        {
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(window, TextRenderingMode.ClearType);
            window.UseLayoutRounding = true;
            window.SnapsToDevicePixels = true;
            window.SourceInitialized += delegate { WindowsNative.SetTitleTheme(new System.Windows.Interop.WindowInteropHelper(window).Handle, dark); };
        }
        public static void FitDialog(Window window, UIElement content)
        {
            var screen = WindowsNative.ScreenAtPointer(); double scale = WindowsNative.MonitorScale(screen);
            window.Width = Math.Min(window.Width, screen.WorkingArea.Width / scale - 24);
            window.MaxHeight = Math.Max(120, screen.WorkingArea.Height / scale - 24);
            var viewer = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            KeepScrollSteadyOnClick(viewer, content);
            window.Content = viewer;
        }
        // 鼠标点击半露在视口边缘的卡片、勾选框或控件时，仅拦截该点击目标因聚焦触发的 RequestBringIntoView 自动弹跳；
        // 键盘方向键 / Tab 导航，以及主动定位其他项的 BringIntoView 仍正常滚动。
        public static void KeepScrollSteadyOnClick(FrameworkElement container, UIElement inner = null)
        {
            int lastDownTick = unchecked(Environment.TickCount - 1000);
            DependencyObject pressedTarget = null;
            container.AddHandler(UIElement.PreviewMouseDownEvent, new System.Windows.Input.MouseButtonEventHandler(delegate(object s, System.Windows.Input.MouseButtonEventArgs e)
            {
                lastDownTick = Environment.TickCount;
                pressedTarget = e.OriginalSource as DependencyObject;
            }), true);
            container.AddHandler(UIElement.PreviewKeyDownEvent, new System.Windows.Input.KeyEventHandler(delegate
            {
                lastDownTick = unchecked(Environment.TickCount - 1000);
                pressedTarget = null;
            }), true);
            RequestBringIntoViewEventHandler guard = delegate(object sender, RequestBringIntoViewEventArgs e)
            {
                if (e.TargetRect != Rect.Empty) return;
                bool mouseHeld = System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed
                    || System.Windows.Input.Mouse.RightButton == System.Windows.Input.MouseButtonState.Pressed;
                if (!mouseHeld && unchecked(Environment.TickCount - lastDownTick) >= 60) return;
                if (pressedTarget != null && e.TargetObject != null && !IsRelatedVisual(pressedTarget, e.TargetObject)) return;
                e.Handled = true;
            };
            if (inner != null)
            {
                inner.AddHandler(FrameworkElement.RequestBringIntoViewEvent, guard);
                return;
            }
            bool wired = false;
            Action wire = delegate
            {
                if (wired) return;
                var sv = container as ScrollViewer ?? FindVisualChild<ScrollViewer>(container);
                var target = sv == null ? null : sv.Content as UIElement;
                if (target != null)
                {
                    wired = true;
                    target.AddHandler(FrameworkElement.RequestBringIntoViewEvent, guard);
                }
            };
            if (container.IsLoaded) wire();
            else container.Loaded += delegate { wire(); };
        }
        static bool IsRelatedVisual(DependencyObject a, DependencyObject b)
        {
            if (ReferenceEquals(a, b)) return true;
            for (var cur = a; cur != null; cur = ParentOf(cur)) if (ReferenceEquals(cur, b)) return true;
            for (var cur = b; cur != null; cur = ParentOf(cur)) if (ReferenceEquals(cur, a)) return true;
            return false;
        }
        static DependencyObject ParentOf(DependencyObject node)
        {
            if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
            return LogicalTreeHelper.GetParent(node);
        }
        static T FindVisualChild<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) return null;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var found = child as T ?? FindVisualChild<T>(child);
                if (found != null) return found;
            }
            return null;
        }
        // 尺寸按鼠标所在屏计算时，定位也对齐到同一块屏的工作区中央；若有 Owner 则让位于 CenterOwner。
        public static void CenterOnPointerScreen(Window window)
        {
            var screen = WindowsNative.ScreenAtPointer();
            double scale = WindowsNative.MonitorScale(screen);
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            Action position = delegate
            {
                if (window.Owner != null) return;
                double areaLeft = screen.WorkingArea.Left / scale;
                double areaTop = screen.WorkingArea.Top / scale;
                double areaWidth = screen.WorkingArea.Width / scale;
                double areaHeight = screen.WorkingArea.Height / scale;
                double w = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
                double h = window.ActualHeight > 0 ? window.ActualHeight : (double.IsNaN(window.Height) ? 420 : window.Height);
                window.Left = Math.Max(areaLeft + 8, Math.Min(areaLeft + areaWidth - w - 8, areaLeft + (areaWidth - w) / 2));
                window.Top = Math.Max(areaTop + 8, Math.Min(areaTop + areaHeight - h - 8, areaTop + (areaHeight - h) / 2));
            };
            window.SourceInitialized += delegate { position(); };
            window.Loaded += delegate { position(); };
        }
        // 无边框弹窗统一支持在非交互空白区拖动，避免遮挡屏幕内容时无法移开。
        public static void EnableDrag(Window window)
        {
            Func<object, bool> draggable = delegate(object source)
            {
                var node = source as DependencyObject;
                while (node != null && node != window)
                {
                    if (node is System.Windows.Controls.Primitives.ButtonBase
                        || node is System.Windows.Controls.Primitives.ScrollBar
                        || node is System.Windows.Controls.Primitives.TextBoxBase
                        || node is System.Windows.Controls.Primitives.Thumb
                        || node is System.Windows.Controls.Primitives.RangeBase) return false;
                    var element = node as FrameworkElement;
                    if (element != null && "nodrag".Equals(element.Tag as string, StringComparison.Ordinal)) return false;
                    node = node is Visual || node is System.Windows.Media.Media3D.Visual3D
                        ? VisualTreeHelper.GetParent(node)
                        : LogicalTreeHelper.GetParent(node);
                }
                return true;
            };
            Point? dragFrom = null;
            window.PreviewMouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (e.ClickCount == 1 && draggable(e.OriginalSource)) dragFrom = e.GetPosition(window);
                else dragFrom = null;
            };
            window.PreviewMouseMove += delegate(object sender, System.Windows.Input.MouseEventArgs e)
            {
                if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { dragFrom = null; return; }
                if (dragFrom == null) return;
                Point now = e.GetPosition(window);
                if (Math.Abs(now.X - dragFrom.Value.X) < 4 && Math.Abs(now.Y - dragFrom.Value.Y) < 4) return;
                dragFrom = null;
                try { window.DragMove(); }
                catch (InvalidOperationException) { }
            };
            window.PreviewMouseLeftButtonUp += delegate { dragFrom = null; };
        }
        public static SolidColorBrush Brush(string value)
        {
            string mapped;
            if (dark && darkMap.TryGetValue(value, out mapped)) value = mapped;
            return (SolidColorBrush)new BrushConverter().ConvertFromString(value);
        }

        // 卡片与面板的底色：浅色是接近纯白，深色是略高于背景的深灰。
        public static Color CardColor { get { return dark ? Color.FromArgb(246, 38, 41, 47) : Color.FromArgb(245, 255, 255, 255); } }
        public static Color CardEdge { get { return dark ? Color.FromRgb(58, 64, 72) : Color.FromRgb(220, 225, 233); } }
        public static Color ShadowColor { get { return dark ? Color.FromRgb(0, 0, 0) : Color.FromRgb(38, 57, 76); } }
        public static void Install(Application app)
        {
            // 渲染模式不再进程级强制软件：进程级 SoftwareOnly 的优先级高于窗口级设置，
            // 会把图片篮子、贴图这些大窗口也压进 CPU 渲染，滚动和缩放每帧整窗重画，明显卡顿。
            // 现在只对反复开关的小型透明挂件逐窗保持软件绘制（见 SoftwareRender/SoftwareRenderMenu），
            // 避免「反复开关面板积累大块图形缓存」的老问题；其余窗口走默认的硬件渲染。
            foreach (var type in new[] { typeof(RadioButton), typeof(CheckBox), typeof(Expander) })
            {
                var controlStyle = new Style(type);
                controlStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#283343")));
                controlStyle.Setters.Add(new Setter(Control.FontFamilyProperty, UiFont));
                app.Resources[type] = controlStyle;
            }
            app.Resources[typeof(ToolTip)] = styles["Hint"];
            app.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = styles["Scroll"];
        }

        // 让单个窗口保持软件渲染（构造函数里调用；真正的设置挂在 HWND 建好之后）。
        public static void SoftwareRender(Window window)
        {
            window.SourceInitialized += delegate
            {
                var source = PresentationSource.FromVisual(window) as System.Windows.Interop.HwndSource;
                if (source != null && source.CompositionTarget != null)
                    source.CompositionTarget.RenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            };
        }

        // 右键菜单、托盘面板这类 ContextMenu 弹在独立 Popup 窗口里，只有打开后才能拿到它的 HwndSource。
        public static void SoftwareRenderMenu(ContextMenu menu)
        {
            menu.Opened += delegate
            {
                var source = PresentationSource.FromVisual(menu) as System.Windows.Interop.HwndSource;
                if (source != null && source.CompositionTarget != null)
                    source.CompositionTarget.RenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            };
        }

        static System.Windows.Media.Imaging.BitmapSource appIcon;
        public static System.Windows.Media.Imaging.BitmapSource AppIcon()
        {
            if (appIcon != null) return appIcon;
            try
            {
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("PickSnap.Icon"))
                {
                    if (stream == null) return null;
                    var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                    System.Windows.Media.Imaging.BitmapFrame best = null;
                    foreach (var f in decoder.Frames)
                        if (f.PixelWidth >= 32 && (best == null || f.PixelWidth < best.PixelWidth)) best = f;
                    if (best == null && decoder.Frames.Count > 0) best = decoder.Frames[decoder.Frames.Count - 1];
                    if (best != null) { best.Freeze(); appIcon = best; }
                }
            }
            catch { }
            return appIcon;
        }

        public static UIElement CloseIcon()
        {
            return new System.Windows.Shapes.Path {
                Width = 10, Height = 10, Data = Geometry.Parse("M1,1 L9,9 M9,1 L1,9"),
                Stroke = Brush("#343D49"), StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
        }

        public static Button Button(string title, Action action, string tag = null)
        {
            var button = new ActionButton { Content = title, Style = ButtonStyle, Tag = tag };
            button.Click += delegate { action(); };
            return button;
        }

        public static Border Card(UIElement content)
        {
            return new Border {
                Child = content, Margin = new Thickness(16), Padding = new Thickness(24), CornerRadius = new CornerRadius(14),
                Background = Brush("#FFFFFF"), BorderBrush = Brush("#E0E4EA"), BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = ShadowColor, BlurRadius = 22, ShadowDepth = 6, Opacity = dark ? 0.34 : 0.16 }
            };
        }
    }
}
