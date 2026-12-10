using Avalonia.Controls;
using Core.Enums;
using Core.Interfaces.Common;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;

namespace Tests
{
    public class MessageTest
        : IMessagesService<IMsBox<ButtonResult>>,
            IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>
    {
        public IMsBox<string> GetMessageBoxCustom(MessageBoxCustomParams CustomParams)
        {
            return new TestMsBox();
        }

        public IMsBox<string> GetMessageBoxCustom(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None
        )
        {
            throw new NotImplementedException();
        }

        public IMsBox<ButtonResult> GetMessageBoxStandard(string title, string message)
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return new TestMsBox();
        }

        public IMsBox<ButtonResult> GetMessageBoxStandard(
            string title,
            string message,
            MyButtonEnum buttons
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return new TestMsBox();
        }

        public IMsBox<ButtonResult> GetMessageBoxStandard(
            string title,
            string message,
            MyButtonEnum buttons,
            MyIcon icon
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return new TestMsBox();
        }
    }
}
