using System.Windows.Controls;

namespace NXDiagnostic.App.Views;

public partial class HardwarePage : UserControl
{
    public HardwarePage()
    {
        InitializeComponent();
        SectionList.SelectionChanged += (_, _) => DetailScroll.ScrollToTop();
    }
}
