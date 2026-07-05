namespace Core.Interfaces.ViewModels
{
    public interface IMainViewModel
    {
        string IncreasePercentTextBox { get; set; }

        Task CheckForUpdates();
        Task ExecuteTasks();
    }
}
