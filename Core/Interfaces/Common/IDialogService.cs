using Core.Enums;

namespace Core.Interfaces.Common
{
    public interface IDialogService
    {
        Task<T> RequiredReturnValueDialogAsync<T>(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None
        );
        Task<bool> QuestionDialogAsync(string title, string message, MyIcon icon = MyIcon.Question);
        Task<bool> OkCancelDialogAsync(string title, string message, MyIcon icon = MyIcon.None);
        Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None);
        Task ShowStandardDialogAsWindowAsync(
            string title,
            string message,
            MyButtonEnum buttons = MyButtonEnum.Ok,
            MyIcon icon = MyIcon.None
        );
    }
}
