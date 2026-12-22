using Mmx200Companion.Core.Device;
using Mmx200Companion.Core.Tests.Fakes;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public class DiagnosticViewModelTests
{
    private readonly DiagnosticLog _log = new();
    private readonly FakeQueue _ui = new();
    private readonly DiagnosticViewModel _viewModel;
    private readonly PropertyChanges _changes;

    public DiagnosticViewModelTests()
    {
        _viewModel = new DiagnosticViewModel(_log, _ui, new FakeTime());
        _changes = new PropertyChanges(_viewModel);
    }

    [Fact]
    public void Add_note_appends_entry_and_clears_text()
    {
        _viewModel.NoteText = "Akku lädt jetzt";

        _viewModel.AddNoteCommand.Execute(null);

        var entry = Assert.Single(_viewModel.Entries);
        Assert.Equal("Akku lädt jetzt", entry.Note);
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 20, 15, 0, TimeSpan.FromHours(1)), entry.Time);
        Assert.Equal(TimeSpan.FromHours(1), entry.Time.Offset); // local time, as in the reports
        Assert.Equal("", _viewModel.NoteText);
        Assert.Contains(nameof(DiagnosticViewModel.NoteText), _changes);
    }

    [Fact]
    public void Blank_note_adds_nothing()
    {
        _viewModel.NoteText = "  ";

        _viewModel.AddNoteCommand.Execute(null);

        Assert.Empty(_viewModel.Entries);
    }

    [Fact]
    public void Entries_follow_the_log_on_the_ui_thread()
    {
        _ui.IsHolding = true;

        _log.Add(Report(1));

        Assert.Empty(_viewModel.Entries);
        Assert.Empty(_changes);

        _ui.RunHeld();

        Assert.Single(_viewModel.Entries);
        Assert.Equal([nameof(DiagnosticViewModel.Entries)], _changes);
    }

    [Fact]
    public void Entries_do_not_change_until_the_next_refresh()
    {
        _log.Add(Report(1));
        var entries = _viewModel.Entries;

        _log.Add(Report(2));

        Assert.Single(entries);
        Assert.Equal(2, _viewModel.Entries.Count);
    }

    // The dongle may send faster than the UI can show it.
    [Fact]
    public void Reports_in_quick_succession_are_shown_with_one_refresh()
    {
        _ui.IsHolding = true;
        for (byte i = 0; i < 10; i++)
            _log.Add(Report(i));

        Assert.Equal(1, _ui.HeldCount);
        _ui.RunHeld();
        Assert.Equal(10, _viewModel.Entries.Count);

        _log.Add(Report(10));
        _ui.RunHeld();
        Assert.Equal(11, _viewModel.Entries.Count);
    }

    [Fact]
    public void Clear_command_empties_the_log()
    {
        _log.Add(Report(1));

        _viewModel.ClearCommand.Execute(null);

        Assert.Empty(_viewModel.Entries);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void Export_is_the_text_of_the_log()
    {
        _log.Add(Report(0x55));

        Assert.Equal(_log.ExportText(), _viewModel.ExportText());
        Assert.Contains("FF90  55", _viewModel.ExportText());
    }

    [Fact]
    public void Commands_can_always_be_executed()
    {
        Assert.True(_viewModel.AddNoteCommand.CanExecute(null));
        Assert.True(_viewModel.ClearCommand.CanExecute(null));
    }

    private static HidReport Report(byte data) => new(DateTimeOffset.UnixEpoch, HidChannel.VendorStatus, [data]);
}
