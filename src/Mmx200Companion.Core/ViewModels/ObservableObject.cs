using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// The base of everything the UI binds to. Unless stated otherwise, view models may only be used
/// on the UI thread, and that is also where they report changes.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Sets the field and reports the change. Returns false if the value is the same.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(name);
        return true;
    }
}
