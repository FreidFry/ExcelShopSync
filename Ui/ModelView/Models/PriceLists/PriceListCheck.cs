using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Прайс-лист в окне проверки перед запуском.</summary>
    /// <param name="edit">Открыть разметку файла; возвращает новое состояние.</param>
    public partial class PriceListCheck(
        IExcelFile file,
        PriceListState state,
        Func<IExcelFile, Task<PriceListState>> edit,
        ILocalizationService localization
    ) : ViewModelBase
    {
        public IExcelFile File => file;
        public string FileName => file.FileName;
        public string FilePath => file.FileLocation;

        public PriceListState State
        {
            get => state;
            private set
            {
                state = value;
                this.RaisePropertyChanged(nameof(State));
                this.RaisePropertyChanged(nameof(Text));
                this.RaisePropertyChanged(nameof(HasProblem));
            }
        }

        public string Text => localization.GetMessageString("PriceListState" + State);

        public bool HasProblem => State is PriceListState.Unknown or PriceListState.Moved;

        [ReactiveCommand]
        private async Task EditAsync() => State = await edit(file);
    }
}
