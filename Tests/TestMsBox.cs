using Avalonia.Controls;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Enums;

namespace Tests
{
    public class TestMsBox : IMsBox<ButtonResult>, IMsBox<string>
    {
        public string InputValue => throw new NotImplementedException();

        public Task<ButtonResult> ShowAsPopupAsync(ContentControl owner) => Task.FromResult(ButtonResult.Ok);

        public Task<ButtonResult> ShowAsPopupAsync(Window owner) => Task.FromResult(ButtonResult.Ok);

        public Task<ButtonResult> ShowAsync() => Task.FromResult(ButtonResult.Ok);

        public Task<ButtonResult> ShowWindowAsync() => Task.FromResult(ButtonResult.Ok);

        public Task<ButtonResult> ShowWindowDialogAsync(Window owner) => Task.FromResult(ButtonResult.Ok);

        Task<string> IMsBox<string>.ShowAsPopupAsync(ContentControl owner) => Task.FromResult(string.Empty);

        Task<string> IMsBox<string>.ShowAsPopupAsync(Window owner) => Task.FromResult(string.Empty);

        Task<string> IMsBox<string>.ShowAsync() => Task.FromResult(string.Empty);

        Task<string> IMsBox<string>.ShowWindowAsync() => Task.FromResult(string.Empty);

        Task<string> IMsBox<string>.ShowWindowDialogAsync(Window owner) => Task.FromResult(string.Empty);
    }
}
