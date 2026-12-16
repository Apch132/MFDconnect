using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Functional separator line. Presentation only.</summary>
public sealed partial class AvionicsSeparatorView : UserControl
{
    public static readonly DependencyProperty IsVerticalProperty =
        DependencyProperty.Register(
            nameof(IsVertical),
            typeof(bool),
            typeof(AvionicsSeparatorView),
            new PropertyMetadata(false, OnChanged));

    public AvionicsSeparatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public bool IsVertical
    {
        get => (bool)GetValue(IsVerticalProperty);
        set => SetValue(IsVerticalProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsSeparatorView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (Rule is null)
        {
            return;
        }

        if (IsVertical)
        {
            Width = 1;
            Height = double.NaN;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Stretch;
            Rule.Width = 1;
            Rule.Height = double.NaN;
            Rule.HorizontalAlignment = HorizontalAlignment.Center;
            Rule.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            Height = 1;
            Width = double.NaN;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Center;
            Rule.Height = 1;
            Rule.Width = double.NaN;
            Rule.HorizontalAlignment = HorizontalAlignment.Stretch;
            Rule.VerticalAlignment = VerticalAlignment.Center;
        }
    }
}
