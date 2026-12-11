using Core.Enums;
using Core.Interfaces.Common;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using Ui.Interfaces;

namespace Ui.Services
{
    /// <summary>
    /// Диалоги MsBox.Avalonia. Модальны к активному окну приложения, а если активно чужое — к верхнему из своих.
    /// </summary>
    public class DialogService : IDialogService
    {
        private readonly IWindowProvider _windowProvider;
        private readonly ILocalizationService _localizationService;
        private readonly IMessagesCustomService<
            IMsBox<string>,
            MessageBoxCustomParams
        > _messageCustom;

        public DialogService(
            IWindowProvider windowProvider,
            ILocalizationService localizationService,
            IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams> messageCustom
        )
        {
            _windowProvider = windowProvider;
            _localizationService = localizationService;
            _messageCustom = messageCustom;
        }

        public async Task<T> RequiredReturnValueDialogAsync<T>(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None
        )
        {
            var activeWindow = _windowProvider.GetActiveWindow();

            string? userAction,
                renamedShop;
            message += "\n";
            do
            {
                var msBox = _messageCustom.GetMessageBoxCustom(title, message, buttons, icon);
                if (activeWindow != null)
                    userAction = await msBox.ShowWindowDialogAsync(activeWindow);
                else
                    userAction = await msBox.ShowAsync();
                renamedShop = NormalizeShopName(msBox.InputValue);
                if ((userAction == buttons.Last() && buttons.Length > 1) || userAction == null!)
                    break;
            } while (string.IsNullOrWhiteSpace(renamedShop));
            if (userAction == buttons.Last() && buttons.Length > 1)
                throw new OperationCanceledException();

            return (T)Convert.ChangeType(renamedShop, typeof(T));
        }

        // Так же, как ShopTemplate.Name, — чтобы введённое имя совпало с ключом шаблона.
        private static string? NormalizeShopName(string? shopName) =>
            shopName?.Trim().Replace(" ", "_").ToUpper();

        public async Task<bool> QuestionDialogAsync(
            string title,
            string message,
            MyIcon icon = MyIcon.Question
        )
        {
            return await ShowAsync(title, message, icon, "ButtonYes", "ButtonNo") == Text("ButtonYes");
        }

        public async Task<bool> OkCancelDialogAsync(
            string title,
            string message,
            MyIcon icon = MyIcon.None
        )
        {
            return await ShowAsync(title, message, icon, "ButtonOk", "ButtonCancel") == Text("ButtonOk");
        }

        public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
            ShowAsync(title, message, icon, "ButtonOk");

        private async Task<string?> ShowAsync(string title, string message, MyIcon icon, params string[] buttonKeys)
        {
            var msBox = _messageCustom.GetMessageBoxCustom(
                title,
                message,
                [.. buttonKeys.Select(Text)],
                icon,
                withInput: false
            );
            var owner = _windowProvider.GetActiveWindow();
            return owner != null ? await msBox.ShowWindowDialogAsync(owner) : await msBox.ShowAsync();
        }

        // Стандартные кнопки MsBox — только на английском, поэтому подписи задаём сами.
        private string Text(string key) => _localizationService.GetMessageString(key);
    }
}
