using GeneratorAttributes;

namespace Ui.UserControls;

public partial class ComboBoxTaskRowControl : TaskRowControl
{
    public ComboBoxTaskRowControl()
    {
        InitializeComponent();
    }

    [GenerateStyledProperty]
    private object? itemsSource,
        selectedItem;
}
