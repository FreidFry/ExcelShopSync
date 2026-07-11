using System.Windows.Input;
using Avalonia.Controls;
using GeneratorAttributes;

namespace Ui.UserControls
{
    public partial class FileListEditControl : UserControl
    {
        public FileListEditControl()
        {
            InitializeComponent();
        }

        [GenerateStyledProperty]
        private string tabItemHeader,
            fileNameColumn,
            aboutButton,
            filePath,
            itemListHeader;

        [GenerateStyledProperty]
        private ICommand removeFileCommand,
            addFileCommand,
            aboutBottonCommand;

        [GenerateStyledProperty]
        private bool isSelectedToRemove;

        IEnumerable<string> Files = [];
    }
}
