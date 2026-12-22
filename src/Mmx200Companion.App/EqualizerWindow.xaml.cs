using System.Windows;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>The equalizers of output and microphone.</summary>
public partial class EqualizerWindow : Window
{
    internal EqualizerWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // Equalizer APO may have been set up since the last time.
        viewModel.RefreshEqualizer();
    }

    /// <summary>Turns to the equalizer of the microphone.</summary>
    public void ShowMic() => MicTab.IsSelected = true;
}
