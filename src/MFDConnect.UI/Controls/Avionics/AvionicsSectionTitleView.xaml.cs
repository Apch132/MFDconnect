using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Section title with optional accessory annotation.</summary>
public sealed partial class AvionicsSectionTitleView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(AvionicsSectionTitleView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty AccessoryProperty =
        DependencyProperty.Register(nameof(Accessory), typeof(string), typeof(AvionicsSectionTitleView),
            new PropertyMetadata(string.Empty, OnChanged));

    public AvionicsSectionTitleView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Accessory
    {
        get => (string)GetValue(AccessoryProperty);
        set => SetValue(AccessoryProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsSectionTitleView v) v.Refresh();
    }

    private void Refresh()
    {
        if (TitleText is null || AccessoryText is null) return;
        TitleText.Text = Title ?? string.Empty;
        var hasAccessory = !string.IsNullOrWhiteSpace(Accessory);
        AccessoryText.Text = Accessory ?? string.Empty;
        AccessoryText.Visibility = hasAccessory ? Visibility.Visible : Visibility.Collapsed;
    }
}