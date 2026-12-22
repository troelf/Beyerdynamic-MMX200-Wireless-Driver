using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>
/// One of the two equalizers with its profiles, or the reason why it cannot be used. Its data context
/// is the main view model.
/// </summary>
public partial class EqSideView : UserControl
{
    /// <summary>The lowest gain of a band. XAML cannot negate a number.</summary>
    public const double MinGainDb = -EqProfile.MaxGainDb;

    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(EqEditorViewModel), typeof(EqSideView));

    public static readonly DependencyProperty IsAvailableProperty = DependencyProperty.Register(
        nameof(IsAvailable), typeof(bool), typeof(EqSideView));

    public static readonly DependencyProperty NotEnabledTextProperty = DependencyProperty.Register(
        nameof(NotEnabledText), typeof(string), typeof(EqSideView));

    public EqSideView() => InitializeComponent();

    /// <summary>The equalizer to show.</summary>
    public EqEditorViewModel? Editor
    {
        get => (EqEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Whether Equalizer APO is enabled for this side.</summary>
    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    /// <summary>What to say if Equalizer APO is installed, but not enabled for this side.</summary>
    public string? NotEnabledText
    {
        get => (string?)GetValue(NotEnabledTextProperty);
        set => SetValue(NotEnabledTextProperty, value);
    }

    // Later, because the box cannot take the focus before it has been laid out.
    private void OnNameBoxVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (NameBox.IsVisible)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                NameBox.Focus();
                NameBox.SelectAll();
            });
        }
    }
}
