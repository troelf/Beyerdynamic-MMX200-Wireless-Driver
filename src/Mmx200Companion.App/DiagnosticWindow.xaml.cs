using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>Shows what the headset reports, and saves it to a file.</summary>
public partial class DiagnosticWindow : Window
{
    private readonly DiagnosticViewModel _viewModel;
    private readonly Action<string> _log;

    // Until the user scrolls up, and again once they are back at the end or everything fits in.
    private bool _followsNewest = true;

    internal DiagnosticWindow(DiagnosticViewModel viewModel, Action<string> log)
    {
        _viewModel = viewModel;
        _log = log;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnReportsScrolled(object sender, ScrollChangedEventArgs e)
    {
        var viewer = (ScrollViewer)e.OriginalSource;
        var isByUser = e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0;
        if (isByUser || viewer.ScrollableHeight == 0)
            _followsNewest = viewer.VerticalOffset >= viewer.ScrollableHeight - 1;
        else if (_followsNewest)
            viewer.ScrollToEnd();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var time = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var dialog = new SaveFileDialog
        {
            FileName = $"mmx200-diagnose-{time}.txt",
            DefaultExt = ".txt",
            Filter = $"{Strings.TextFiles} (*.txt)|*.txt",
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            // UTF-8, because of the notes.
            File.WriteAllText(dialog.FileName, _viewModel.ExportText());
            SaveResult.Text = string.Format(Strings.Saved, dialog.FileName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log($"cannot save the diagnostic log: {exception.Message}");
            SaveResult.Text = string.Format(Strings.SaveFailed, exception.Message);
        }

        SaveResult.Visibility = Visibility.Visible;
    }
}
