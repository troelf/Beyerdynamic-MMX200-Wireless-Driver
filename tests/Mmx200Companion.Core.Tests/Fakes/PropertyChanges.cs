using System.ComponentModel;

namespace Mmx200Companion.Core.Tests.Fakes;

/// <summary>Records the names of the properties an object reports as changed.</summary>
internal sealed class PropertyChanges : List<string?>
{
    public PropertyChanges(INotifyPropertyChanged source) =>
        source.PropertyChanged += (_, e) => Add(e.PropertyName);
}
