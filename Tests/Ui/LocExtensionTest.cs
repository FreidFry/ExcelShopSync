using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Localization;

namespace Tests.Ui
{
    public class LocExtensionTest
    {
        // Подписка на смену языка держала в памяти каждое закрытое окно.
        [Fact]
        public void Control_IsCollectedAfterUse()
        {
            var control = Create();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(control.IsAlive);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference Create()
        {
            var target = new Target(new TextBlock());
            new LocExtension("MainWindow.Title").ProvideValue(target);
            return new WeakReference(target.TargetObject);
        }

        private sealed class Target(object control) : IServiceProvider, IProvideValueTarget
        {
            public object TargetObject => control;
            public object TargetProperty => TextBlock.TextProperty;

            public object? GetService(Type serviceType) => serviceType == typeof(IProvideValueTarget) ? this : null;
        }
    }
}
