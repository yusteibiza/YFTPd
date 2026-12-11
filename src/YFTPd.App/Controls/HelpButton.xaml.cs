using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace YFTPd.App.Controls;

public sealed partial class HelpButton : UserControl
{
    public static readonly DependencyProperty HelpTitleProperty = DependencyProperty.Register(
        nameof(HelpTitle),
        typeof(string),
        typeof(HelpButton),
        new PropertyMetadata("Ayuda"));

    public static readonly DependencyProperty HelpTextProperty = DependencyProperty.Register(
        nameof(HelpText),
        typeof(string),
        typeof(HelpButton),
        new PropertyMetadata(string.Empty));

    public HelpButton()
    {
        InitializeComponent();
    }

    public string HelpTitle
    {
        get => (string)GetValue(HelpTitleProperty);
        set => SetValue(HelpTitleProperty, value);
    }

    public string HelpText
    {
        get => (string)GetValue(HelpTextProperty);
        set => SetValue(HelpTextProperty, value);
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(HelpText))
        {
            return;
        }

        var panel = new StackPanel
        {
            Spacing = 8,
            MaxWidth = 340,
        };

        panel.Children.Add(new TextBlock
        {
            Text = HelpTitle,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextWrapping = TextWrapping.Wrap,
        });

        panel.Children.Add(new TextBlock
        {
            Text = HelpText,
            Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            TextWrapping = TextWrapping.Wrap,
        });

        var flyout = new Flyout
        {
            Content = new Border
            {
                Padding = new Thickness(4),
                Child = panel,
            },
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = (Style)Application.Current.Resources["HelpFlyoutPresenterStyle"],
        };

        flyout.ShowAt(HelpRoot);
    }
}
