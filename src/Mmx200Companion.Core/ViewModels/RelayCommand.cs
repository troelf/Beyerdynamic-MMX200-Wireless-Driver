using System.Windows.Input;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>A command without parameter that can always be executed.</summary>
public sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
