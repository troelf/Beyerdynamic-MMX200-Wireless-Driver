using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>How to set up Equalizer APO. Shown in place of an equalizer that would have no effect.</summary>
public partial class EqSetupView : UserControl
{
    public static readonly DependencyProperty NotEnabledTextProperty = DependencyProperty.Register(
        nameof(NotEnabledText), typeof(string), typeof(EqSetupView));

    public EqSetupView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => Result.Text = "";
    }

    /// <summary>What to say if Equalizer APO is installed, but not enabled for the headset.</summary>
    public string? NotEnabledText
    {
        get => (string?)GetValue(NotEnabledTextProperty);
        set => SetValue(NotEnabledTextProperty, value);
    }

    private void OnCheckClick(object sender, RoutedEventArgs e)
    {
        (DataContext as MainViewModel)?.RefreshEqualizer();

        // Only seen if nothing has changed. Otherwise this view goes away.
        Result.Text = string.Format(CultureInfo.CurrentCulture, Strings.CheckedAt, DateTime.Now);
    }
}
