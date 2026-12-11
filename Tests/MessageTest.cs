using Avalonia.Controls;
using Core.Enums;
using Core.Interfaces.Common;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;

namespace Tests
{
    public class MessageTest
        : IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>
    {
        public IMsBox<string> GetMessageBoxCustom(MessageBoxCustomParams CustomParams)
        {
            return new TestMsBox();
        }

        public IMsBox<string> GetMessageBoxCustom(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None,
            bool withInput = true
        )
        {
            throw new NotImplementedException();
        }
    }
}
