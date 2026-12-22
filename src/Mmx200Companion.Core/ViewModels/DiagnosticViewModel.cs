using System.Windows.Input;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>Shows the diagnostic log and lets the user add notes to it.</summary>
public sealed class DiagnosticViewModel : ObservableObject
{
    private readonly DiagnosticLog _log;
    private readonly IUiDispatcher _ui;
    private readonly TimeProvider _time;

    private bool _isRefreshPosted;
    private IReadOnlyList<DiagnosticEntry> _entries;
    private string _noteText = "";

    public DiagnosticViewModel(DiagnosticLog log, IUiDispatcher ui, TimeProvider time)
    {
        _log = log;
        _ui = ui;
        _time = time;
        _entries = log.Entries;

        AddNoteCommand = new RelayCommand(AddNote);
        ClearCommand = new RelayCommand(log.Clear);
        log.Changed += OnLogChanged;
    }

    /// <summary>The entries at the time of the last refresh, oldest first.</summary>
    public IReadOnlyList<DiagnosticEntry> Entries
    {
        get => _entries;
        private set => SetProperty(ref _entries, value);
    }

    public string NoteText
    {
        get => _noteText;
        set => SetProperty(ref _noteText, value);
    }

    /// <summary>Adds the text as a note, unless it is blank, and clears it.</summary>
    public ICommand AddNoteCommand { get; }

    public ICommand ClearCommand { get; }

    public string ExportText() => _log.ExportText();

    private void AddNote()
    {
        _log.AddNote(NoteText, _time.GetLocalNow());
        NoteText = "";
    }

    // On any thread. No more than one refresh is waiting at a time, so that many reports in a short
    // time do not flood the UI thread.
    private void OnLogChanged()
    {
        if (!Interlocked.Exchange(ref _isRefreshPosted, true))
            _ui.Post(Refresh);
    }

    private void Refresh()
    {
        // First, so that a change from now on leads to another refresh.
        Interlocked.Exchange(ref _isRefreshPosted, false);
        Entries = _log.Entries;
    }
}
