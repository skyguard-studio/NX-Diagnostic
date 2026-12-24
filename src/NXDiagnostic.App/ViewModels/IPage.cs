using NXDiagnostic.Core.Sensors;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

public interface IPage
{
    string Title { get; }

    SymbolRegular Icon { get; }

    /// <summary>Called on the window's thread, only for the visible page.</summary>
    void Update(SensorSession session);
}
