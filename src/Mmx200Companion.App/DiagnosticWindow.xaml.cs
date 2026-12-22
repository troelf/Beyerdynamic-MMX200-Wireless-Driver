using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>Shows what the headset reports, and saves it to a file.</summary>
public partial class DiagnosticWindow : Window
{
    private readonly DiagnosticViewModel _viewModel;
    private readonly Action<string> _log;
    private readonly FollowTail _tail = new();

    // Of the list; null until it reports its position for the first time.
    private ScrollViewer? _viewer;
    private bool _isJumping;

    internal DiagnosticWindow(DiagnosticViewModel viewModel, Action<string> log)
    {
        _viewModel = viewModel;
        _log = log;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnReportsScrolled(object sender, ScrollChangedEventArgs e)
    {
        _viewer = (ScrollViewer)e.OriginalSource;
        if (!_isJumping
            && _tail.OnScrolled(e.ExtentHeightChange, e.VerticalChange, e.VerticalOffset, e.ViewportHeight, e.ExtentHeight))
        {
            JumpToEnd();
        }
    }

    // WPF moves the list when it gets another size, which then looks as if the user had done it.
    private void OnReportsResized(object sender, SizeChangedEventArgs e)
    {
        if (_tail.IsFollowing)
            JumpToEnd();
    }

    // As soon as the layout is done, and before the next input.
    private void JumpToEnd() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
    {
        if (_viewer is null)
            return;

        _tail.Resume();
        _isJumping = true;

        // If the rows differ in height, WPF may need more than one try.
        for (var tries = 0; tries < 3; tries++)
        {
            _viewer.ScrollToEnd();
            _viewer.UpdateLayout();
        }

        _isJumping = false;
    });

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
