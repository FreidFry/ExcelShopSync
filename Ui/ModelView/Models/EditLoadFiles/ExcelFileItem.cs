using System.Windows.Input;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace Ui.ModelView.Models.EditLoadFiles
{
    public partial class ExcelFileItem : ReactiveObject
    {
        [Reactive]
        public partial bool IsSelectedToRemove { get; set; }

        [Reactive]
        public partial string Name { get; set; }

        public string FilePath { get; init; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public ExcelFileItem(string path)
        {
            Name = Path.GetFileNameWithoutExtension(path);
            IsSelectedToRemove = false;
            FilePath = path;
        }

#if DESIGNER
        public ExcelFileItem() { }
#endif
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

        public ICommand ShowInfoCommand { get; set; }
    }
}
