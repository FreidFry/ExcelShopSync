using Core.Enums;
using Core.Interfaces.Common;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using MsBox.Avalonia.Models;

namespace Ui.Services
{
    public class Messages
        : IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>
    {
        public IMsBox<string> GetMessageBoxCustom(MessageBoxCustomParams CustomParams)
        {
            return MsBox.Avalonia.MessageBoxManager.GetMessageBoxCustom(CustomParams);
        }

        public IMsBox<string> GetMessageBoxCustom(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None,
            bool withInput = true
        )
        {
            var customParams = new MessageBoxCustomParams
            {
                ButtonDefinitions = buttons.Select(
                    (b, i) =>
                        new ButtonDefinition
                        {
                            Name = b,
                            // Enter — первая кнопка, Esc — последняя.
                            IsDefault = i == 0,
                            IsCancel = i == buttons.Length - 1,
                        }
                ),
                ContentTitle = title,
                InputParams = withInput ? new InputParams() : null,
                ContentMessage = message,
                Icon = MapIcon(icon),
            };
            return MsBox.Avalonia.MessageBoxManager.GetMessageBoxCustom(customParams);
        }

        #region MAPS

        private static Icon MapIcon(MyIcon i)
        {
            return i switch
            {
                MyIcon.None => Icon.None,
                MyIcon.Warning => Icon.Warning,
                MyIcon.Error => Icon.Error,
                MyIcon.Question => Icon.Question,
                _ => Icon.None,
            };
        }
        #endregion
    }
}
