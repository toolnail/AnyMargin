using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace AnyMargin
{
    internal sealed class ProviderPicker : ComboBox
    {
        internal ChatProvider SelectedProvider => (SelectedItem as ProviderPickerOption)?.Provider;

        internal ProviderPicker(ChatProvider selected, Brush foreground, Brush background, Brush border, bool dark)
        {
            Foreground = foreground;
            Background = background;
            BorderBrush = border;
            FontSize = 14;
            MinHeight = 30;
            MaxWidth = 183;
            HorizontalAlignment = HorizontalAlignment.Left;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            bool highContrast = SystemParameters.HighContrast;
            Resources["ProviderText"] = highContrast ? SystemColors.WindowTextBrush : foreground;
            Resources["ProviderSurface"] = highContrast ? SystemColors.WindowBrush : background;
            Resources["ProviderBorder"] = highContrast ? SystemColors.WindowTextBrush : border;
            Resources["ProviderHover"] = highContrast ? SystemColors.HighlightBrush : MakeBrush(dark ? "#303C3A" : "#EAF2EF");
            Resources["ProviderShellHover"] = highContrast ? SystemColors.WindowBrush : Resources["ProviderHover"];
            Resources["ProviderHoverText"] = highContrast ? SystemColors.HighlightTextBrush : foreground;
            Resources["ProviderSelected"] = highContrast ? SystemColors.HighlightBrush : MakeBrush(dark ? "#344745" : "#E0EFE9");
            Resources["ProviderFocus"] = highContrast ? SystemColors.WindowTextBrush : MakeBrush(dark ? "#93D0BE" : "#156453");
            Template = (ControlTemplate)XamlReader.Parse(PickerTemplate);
            ItemContainerStyle = (Style)XamlReader.Parse(OptionStyle);
            ItemTemplate = DisplayTemplate();

            var options = ChatProvider.All.Select(provider => new ProviderPickerOption(provider, ProviderLogo.For(provider, dark))).ToArray();
            ItemsSource = options;
            SelectedItem = options.FirstOrDefault(option => option.Provider == selected) ?? options[0];
            TextSearch.SetTextPath(this, nameof(ProviderPickerOption.Name));
        }

        private static DataTemplate DisplayTemplate()
        {
            var row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            row.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);

            var icon = new FrameworkElementFactory(typeof(Image));
            icon.SetValue(WidthProperty, 22d);
            icon.SetValue(HeightProperty, 22d);
            icon.SetValue(MarginProperty, new Thickness(0, 0, 7, 0));
            icon.SetBinding(Image.SourceProperty, new Binding(nameof(ProviderPickerOption.Icon)));
            row.AppendChild(icon);

            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            name.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            name.SetBinding(TextBlock.TextProperty, new Binding(nameof(ProviderPickerOption.Name)));
            row.AppendChild(name);
            return new DataTemplate { VisualTree = row };
        }

        private static Brush MakeBrush(string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            return brush;
        }

        private const string PickerTemplate = @"
<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
  <Grid>
    <Border x:Name=""Shell"" Background=""{DynamicResource ProviderSurface}""
            BorderBrush=""{DynamicResource ProviderBorder}"" BorderThickness=""1"" CornerRadius=""7"" />
    <ToggleButton x:Name=""Toggle"" Focusable=""False"" ClickMode=""Press""
                  IsChecked=""{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"">
      <ToggleButton.Template>
        <ControlTemplate TargetType=""ToggleButton"">
          <Border Background=""Transparent"" CornerRadius=""7"">
            <Path Data=""M 0 0 L 4 4 L 8 0"" Stroke=""{DynamicResource ProviderText}"" StrokeThickness=""1.4""
                  StrokeLineJoin=""Round"" StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round""
                  HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,9,0"" />
          </Border>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Content=""{TemplateBinding SelectionBoxItem}""
                      ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                      ContentTemplateSelector=""{TemplateBinding ItemTemplateSelector}""
                      TextElement.Foreground=""{DynamicResource ProviderText}""
                      HorizontalAlignment=""Left"" VerticalAlignment=""Center""
                      Margin=""6,3,25,3"" IsHitTestVisible=""False"" />
    <Popup x:Name=""PART_Popup"" IsOpen=""{TemplateBinding IsDropDownOpen}"" Placement=""Bottom""
           AllowsTransparency=""True"" Focusable=""False"" VerticalOffset=""3"">
      <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""{TemplateBinding MaxDropDownHeight}""
              Background=""{DynamicResource ProviderSurface}"" BorderBrush=""{DynamicResource ProviderBorder}""
              BorderThickness=""1"" CornerRadius=""7"" Padding=""3"">
        <ScrollViewer Focusable=""False"" HorizontalScrollBarVisibility=""Disabled"" VerticalScrollBarVisibility=""Auto"">
          <ItemsPresenter />
        </ScrollViewer>
      </Border>
    </Popup>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property=""IsMouseOver"" Value=""True"">
      <Setter TargetName=""Shell"" Property=""Background"" Value=""{DynamicResource ProviderShellHover}"" />
    </Trigger>
    <Trigger Property=""IsKeyboardFocusWithin"" Value=""True"">
      <Setter TargetName=""Shell"" Property=""BorderBrush"" Value=""{DynamicResource ProviderFocus}"" />
    </Trigger>
    <Trigger Property=""IsDropDownOpen"" Value=""True"">
      <Setter TargetName=""Shell"" Property=""BorderBrush"" Value=""{DynamicResource ProviderFocus}"" />
    </Trigger>
    <Trigger Property=""IsEnabled"" Value=""False"">
      <Setter Property=""Opacity"" Value=""0.55"" />
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";

        private const string OptionStyle = @"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBoxItem"">
  <Setter Property=""Foreground"" Value=""{DynamicResource ProviderText}"" />
  <Setter Property=""AutomationProperties.Name"" Value=""{Binding Name}"" />
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ComboBoxItem"">
        <Border x:Name=""Row"" Background=""Transparent"" CornerRadius=""5"" Padding=""7,4,13,4"">
          <ContentPresenter Content=""{TemplateBinding Content}""
                            ContentTemplate=""{TemplateBinding ContentTemplate}""
                            TextElement.Foreground=""{TemplateBinding Foreground}""
                            VerticalAlignment=""Center"" />
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsSelected"" Value=""True"">
            <Setter TargetName=""Row"" Property=""Background"" Value=""{DynamicResource ProviderSelected}"" />
            <Setter Property=""Foreground"" Value=""{DynamicResource ProviderHoverText}"" />
          </Trigger>
          <Trigger Property=""IsHighlighted"" Value=""True"">
            <Setter TargetName=""Row"" Property=""Background"" Value=""{DynamicResource ProviderHover}"" />
            <Setter Property=""Foreground"" Value=""{DynamicResource ProviderHoverText}"" />
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
    }

    internal sealed class ProviderPickerOption
    {
        internal ProviderPickerOption(ChatProvider provider, ImageSource icon)
        {
            Provider = provider;
            Icon = icon;
        }

        internal ChatProvider Provider { get; }
        public string Name => Provider.Name;
        public ImageSource Icon { get; }

        public override string ToString() => Name;
    }
}
