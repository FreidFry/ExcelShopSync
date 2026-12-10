using Business.Factories;
using Core.Attributes;
using Core.Interfaces.Operations;
using Core.Properties;
using Ui.ModelView.View;

namespace Tests.Factories
{
    public class ProcessingOrderTest
    {
        [Theory]
        [InlineData(0, 1)]
        [InlineData(10, 1.1)]
        [InlineData(99, 1.99)]
        [InlineData(100, 1)]
        [InlineData(110, 1.1)]
        [InlineData(200, 2)]
        [InlineData(250, 2.5)]
        public void TryGetPriceMultiplier_FollowsReadmeRules(double input, double expected)
        {
            Assert.True(ProductProcessingOptions.TryGetPriceMultiplier((decimal)input, out var multiplier));
            Assert.Equal((decimal)expected, multiplier);
        }

        [Fact]
        public void TryGetPriceMultiplier_Negative_ReturnsFalse() =>
            Assert.False(ProductProcessingOptions.TryGetPriceMultiplier(-5, out _));

        [Fact]
        public void SortByOrder_UsesAttributeOrder_RemovesDuplicatesAndSave()
        {
            var increase = new IncreaseLike();
            var sync = new SyncLike();
            var save = new SaveLike();

            var sorted = OperationTaskFactory.SortByOrder([increase, save, sync, sync]);

            Assert.Equal<IExecuteOperation>([sync, increase], sorted);
        }

        [Fact]
        public void CheckBoxChange_ToggleOffAndOn_KeepsSingleEntry()
        {
            var options = new ProductProcessingOptions();
            var vm = new MainViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!, options, null!, null!, null!);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            vm.CheckBoxChange(false, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            Assert.Empty(vm.TasksToRun);
            Assert.False(options.ShouldIncreasePrices);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            Assert.Equal([nameof(ProductProcessingOptions.ShouldIncreasePrices)], vm.TasksToRun);
            Assert.True(options.ShouldIncreasePrices);
        }

        [Fact]
        public void SubTask_RunsOnlyWhileParentTaskIsChecked()
        {
            var options = new ProductProcessingOptions();
            var vm = new MainViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!, options, null!, null!, null!);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldZeroMissingStock));
            Assert.Empty(vm.EffectiveTasks);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldFindMissingProducts));
            Assert.Equal(
                [nameof(ProductProcessingOptions.ShouldZeroMissingStock), nameof(ProductProcessingOptions.ShouldFindMissingProducts)],
                vm.EffectiveTasks
            );
            Assert.NotNull(vm.MissingSummary);

            // Выбор подпункта запоминается, хотя без основной задачи он не выполняется.
            vm.CheckBoxChange(false, nameof(ProductProcessingOptions.ShouldFindMissingProducts));
            Assert.Empty(vm.EffectiveTasks);
            Assert.Contains(nameof(ProductProcessingOptions.ShouldZeroMissingStock), vm.TasksToRun);
        }

        [Fact]
        public void MarkupSummary_ShowsPercentAndRounding()
        {
            var options = new ProductProcessingOptions();
            var vm = new MainViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!, options, null!, null!, null!);

            vm.IncreasePercentTextBox = "110";
            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldRoundPrices));

            Assert.Equal("+10% · SummaryRounded", vm.MarkupSummary);
            Assert.Equal("SummaryRounded", vm.PriceSummary);
        }

        [Fact]
        public void CheckBoxChange_RoundPrices_IsOptionNotTask()
        {
            var options = new ProductProcessingOptions();
            var vm = new MainViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!, options, null!, null!, null!);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldRoundPrices));

            Assert.True(options.ShouldRoundPrices);
            Assert.Empty(vm.TasksToRun);
        }

        [Theory]
        [InlineData("10", 1.1)]
        [InlineData("110", 1.1)]
        [InlineData(" 15,5 ", 1.155)]
        public void TryParsePercent_Valid(string text, decimal multiplier)
        {
            Assert.True(MainViewModel.TryParsePercent(text, out _, out var result));
            Assert.Equal(multiplier, result);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("-5")]
        [InlineData(null)]
        public void TryParsePercent_Invalid(string? text) =>
            Assert.False(MainViewModel.TryParsePercent(text, out _, out _));

        [Fact]
        public void PercentInvalid_OnlyWhenIncreaseSelected()
        {
            var vm = new MainViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!, new ProductProcessingOptions(), null!, null!, null!);
            Assert.False(vm.IsPercentInvalid);
            Assert.True(vm.CanRun);

            vm.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            Assert.True(vm.IsPercentInvalid);
            Assert.False(vm.CanRun);

            vm.IncreasePercentTextBox = "10";
            Assert.False(vm.IsPercentInvalid);
            Assert.True(vm.CanRun);

            vm.IncreasePercentTextBox = "abc";
            vm.CheckBoxChange(false, nameof(ProductProcessingOptions.ShouldIncreasePrices));
            Assert.False(vm.IsPercentInvalid);
        }

        private abstract class FakeOperation : IExecuteOperation
        {
            public List<string> Errors { get; } = [];
            public Task Execute() => Task.CompletedTask;
        }

        [Task("Increase", 6)]
        private sealed class IncreaseLike : FakeOperation;

        [Task("Sync", 0)]
        private sealed class SyncLike : FakeOperation;

        [Task("SavePackages", int.MaxValue)]
        private sealed class SaveLike : FakeOperation;
    }
}
