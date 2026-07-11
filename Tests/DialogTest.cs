using Core.Enums;
using Core.Interfaces.Common;

namespace Tests
{
    public class DialogTest : IDialogService
    {
        public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None)
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return Task.CompletedTask;
        }

        public Task ShowStandardDialogAsWindowAsync(
            string title,
            string message,
            MyButtonEnum buttons = MyButtonEnum.Ok,
            MyIcon icon = MyIcon.None
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return Task.CompletedTask;
        }

        public Task<bool> QuestionDialogAsync(
            string title,
            string message,
            MyIcon icon = MyIcon.Question
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return Task.FromResult(true);
        }

        public Task<bool> OkCancelDialogAsync(
            string title,
            string message,
            MyIcon icon = MyIcon.None
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return Task.FromResult(true);
        }

        public Task<T> RequiredReturnValueDialogAsync<T>(
            string title,
            string message,
            string[] buttons,
            MyIcon icon = MyIcon.None
        )
        {
            Console.WriteLine($"=> {title}");
            Console.WriteLine(message);
            return Task.FromResult(default(T)!);
        }
    }
}
