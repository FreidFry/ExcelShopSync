using ReactiveUI;

namespace Ui.ModelView.Base
{
    // ReactiveObject даёт INotifyPropertyChanged; свойства объявляются через [Reactive]
    // (ReactiveUI.SourceGenerators), команды — через [ReactiveCommand], а не вручную через поле + SetProperty.
    public abstract class ViewModelBase : ReactiveObject { }
}
