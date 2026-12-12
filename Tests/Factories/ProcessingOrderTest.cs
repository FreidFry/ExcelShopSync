using Core.Operations;
using Core.Properties;
using Localization;
using Ui.ModelView.Models.Tasks;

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
        public void InRunOrder_IgnoresCheckOrder_RemovesDuplicatesAndUnknown()
        {
            var order = TestTasks
                .Catalog()
                .InRunOrder(
                    [
                        OperationIds.FindMissingProducts,
                        OperationIds.IncreasePrices,
                        "NoSuchTask",
                        OperationIds.ZeroMissingStock,
                        OperationIds.SyncAvailability,
                        OperationIds.SyncPrices,
                        OperationIds.SyncPrices,
                    ]
                )
                .Select(o => o.Id);

            // Наценка — после переноса цен, обнуление — после переноса наличия.
            Assert.Equal(
                [
                    OperationIds.SyncPrices,
                    OperationIds.IncreasePrices,
                    OperationIds.SyncAvailability,
                    OperationIds.FindMissingProducts,
                    OperationIds.ZeroMissingStock,
                ],
                order
            );
        }

        [Fact]
        public void Catalog_DuplicateId_Throws() =>
            Assert.Throws<InvalidOperationException>(() =>
                new OperationCatalog([new("A", "F.A"), new("A", "F.A")])
            );

        [Fact]
        public void Catalog_UnknownParent_Throws() =>
            Assert.Throws<InvalidOperationException>(() =>
                new OperationCatalog([new("A", "F.A") { ParentIds = ["B"] }])
            );

        private static string RunOrder(params OperationInfo[] operations) =>
            string.Join(" ", OperationGraph.Sort(operations).Select(o => o.Id));

        // Модуль знает только имена встроенных операций и зарегистрирован последним.
        [Fact]
        public void Graph_ModuleOperation_IsPlacedBetweenBuiltIn()
        {
            List<OperationInfo> operations =
            [
                .. TestTasks.Catalog().Operations,
                new("Custom", "F.C")
                {
                    RunAfter = [OperationIds.IncreasePrices],
                    RunBefore = [OperationIds.ZeroMissingStock],
                },
            ];

            Assert.Equal(
                [
                    OperationIds.SyncPrices,
                    OperationIds.IncreasePrices,
                    OperationIds.RoundPrices,
                    OperationIds.SyncAvailability,
                    OperationIds.SyncQuantities,
                    OperationIds.SyncDiscounts,
                    OperationIds.SyncDiscountDate,
                    OperationIds.FindMissingProducts,
                    "Custom",
                    OperationIds.ZeroMissingStock,
                ],
                OperationGraph.Sort(operations).Select(o => o.Id)
            );
        }

        [Fact]
        public void Graph_WithoutDependencies_KeepsRegistrationOrder() =>
            Assert.Equal("B C A", RunOrder(new("B", "F.B"), new("C", "F.C"), new("A", "F.A")));

        [Fact]
        public void Graph_DependsOn_WinsOverRegistrationOrder() =>
            Assert.Equal("B A", RunOrder(new("A", "F.A") { DependsOn = ["B"] }, new("B", "F.B")));

        [Fact]
        public void Graph_UnknownSoftDependency_IsIgnored() =>
            Assert.Equal("A", RunOrder(new OperationInfo("A", "F.A") { RunAfter = ["X"], RunBefore = ["Y"] }));

        [Fact]
        public void Graph_UnknownHardDependency_NamesBoth()
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                RunOrder(new OperationInfo("A", "F.A") { DependsOn = ["X"] })
            );
            Assert.Equal("Operation 'A' depends on 'X', which is not registered.", error.Message);
        }

        // D от цикла зависит, но сама в него не входит.
        [Fact]
        public void Graph_Cycle_IsShownInRunOrder()
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                RunOrder(
                    new("D", "F.D") { RunAfter = ["C"] },
                    new("A", "F.A") { RunAfter = ["C"], RunBefore = ["B"] },
                    new("B", "F.B"),
                    new("C", "F.C") { DependsOn = ["B"] }
                )
            );
            Assert.Equal("Operations depend on each other: C -> A -> B -> C.", error.Message);
        }

        // B не выбрана, но порядок «A → B → C» остаётся.
        [Fact]
        public void InRunOrder_KeepsOrderThroughUnselectedOperation()
        {
            var catalog = new OperationCatalog(
                [new("C", "F.C") { RunAfter = ["B"] }, new("B", "F.B") { RunAfter = ["A"] }, new("A", "F.A")]
            );

            Assert.Equal(["A", "C"], catalog.InRunOrder(["C", "A"]).Select(o => o.Id));
        }

        // A пропускается из-за B, но если B сама пропущена из-за C, работу A никто не сделал бы.
        [Theory]
        [InlineData("A", "A")]
        [InlineData("A B", "B")]
        [InlineData("B C", "C")]
        [InlineData("A B C", "A C")]
        public void RemoveSkipped_LooksAtRunningOperationsOnly(string selected, string expected)
        {
            var catalog = new OperationCatalog(
                [new("A", "F.A") { SkipWhen = ["B", "X"] }, new("B", "F.B") { SkipWhen = ["C"] }, new("C", "F.C")]
            );

            var running = OperationGraph.RemoveSkipped(catalog.InRunOrder(selected.Split(' ')));

            Assert.Equal(expected, string.Join(" ", running.Select(o => o.Id)));
        }

        [Fact]
        public void Graph_OperationsSkippingEachOther_Throw()
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                RunOrder(new("A", "F.A") { SkipWhen = ["B"] }, new("B", "F.B") { SkipWhen = ["A"] })
            );
            Assert.Equal("Operations skip each other: A -> B -> A.", error.Message);
        }

        [Fact]
        public void NeedsSource_IgnoresSkippedTask()
        {
            var catalog = new OperationCatalog(
                [
                    new("A", "MainWindow.FindMissing") { GroupKey = "MainWindow.GroupCheck", SkipWhen = ["B"] },
                    new("B", "MainWindow.FindMissing") { GroupKey = "MainWindow.GroupCheck", NeedsSource = false },
                ]
            );
            var tasks = new TaskList(catalog, new ProductProcessingOptions(), []);

            tasks.Check("A");
            Assert.True(tasks.NeedsSource);
            tasks.Check("B");
            Assert.False(tasks.NeedsSource);
        }

        // Ради этого всё и сделано: описания достаточно, чтобы операция появилась в окне.
        [Fact]
        public void NewOperation_AppearsInTaskList()
        {
            var options = new ProductProcessingOptions();
            var catalog = new OperationCatalog(
                [
                    .. TestTasks.Catalog().Operations,
                    new("Custom", "MainWindow.FindMissing") { GroupKey = "MainWindow.GroupCheck" },
                ]
            );
            var tasks = new TaskList(catalog, options, []);

            Assert.Equal(4, tasks.Groups.Count);
            Assert.Equal("Custom", tasks.Groups[^1].Items[^1].Id);

            tasks.Check("Custom");
            Assert.Equal(["Custom"], tasks.Effective);
            Assert.True(options.IsSelected("Custom"));
        }

        // Строки берутся по ключам из описаний, и опечатку в ключе компилятор не увидит.
        [Fact]
        public void AllTasks_HaveTexts()
        {
            static void Verify(string? text) => Assert.False(string.IsNullOrEmpty(text) || text.StartsWith('['), text);

            var groups = TestTasks.Create().Groups;
            foreach (var group in groups)
                Verify(group.Title);
            foreach (var item in groups.SelectMany(g => g.Items).SelectMany(i => i.Details?.Items.Prepend(i) ?? [i]))
            {
                Verify(item.Title);
                Verify(item.Description);
            }
        }

        [Fact]
        public void Task_ToggleOffAndOn_KeepsSingleEntry()
        {
            var options = new ProductProcessingOptions();
            var tasks = TestTasks.Create(options);

            tasks.Check(OperationIds.IncreasePrices);
            tasks.Check(OperationIds.IncreasePrices, false);
            Assert.Empty(tasks.Selected);
            Assert.False(options.IsSelected(OperationIds.IncreasePrices));

            tasks.Check(OperationIds.IncreasePrices);
            tasks.Check(OperationIds.IncreasePrices);
            Assert.Equal([OperationIds.IncreasePrices], tasks.Selected);
            Assert.True(options.IsSelected(OperationIds.IncreasePrices));
        }

        [Fact]
        public void SubTask_RunsOnlyWhileParentTaskIsChecked()
        {
            var tasks = TestTasks.Create();

            tasks.Check(OperationIds.ZeroMissingStock);
            Assert.Empty(tasks.Effective);

            tasks.Check(OperationIds.FindMissingProducts);
            Assert.Equal([OperationIds.FindMissingProducts, OperationIds.ZeroMissingStock], tasks.Effective);
            Assert.NotNull(tasks.Find(OperationIds.FindMissingProducts)!.Summary);

            // Выбор подпункта запоминается, хотя без основной задачи он не выполняется.
            tasks.Check(OperationIds.FindMissingProducts, false);
            Assert.Empty(tasks.Effective);
            Assert.Contains(OperationIds.ZeroMissingStock, tasks.Selected);
        }

        [Fact]
        public void Summary_ShowsPercentAndRounding()
        {
            var tasks = TestTasks.Create();
            var markup = tasks.Find(OperationIds.IncreasePrices)!;
            var rounded = Loc.Instance["MainWindow.SummaryRounded"];

            markup.Details!.Editor!.Value = "110";
            tasks.Check(OperationIds.RoundPrices);

            Assert.Equal($"+10% · {rounded}", markup.Summary);
            Assert.Equal(rounded, tasks.Find(OperationIds.SyncPrices)!.Summary);
        }

        // Округление показано у двух задач, но это один и тот же флажок.
        [Fact]
        public void SharedOption_IsSameItemInBothTasks()
        {
            var tasks = TestTasks.Create();
            var sync = tasks.Find(OperationIds.SyncPrices)!;
            var markup = tasks.Find(OperationIds.IncreasePrices)!;

            Assert.Same(sync.Details!.Items[0], markup.Details!.Items[0]);
        }

        [Fact]
        public void IsPartial_WhileSubItemIsNotChecked()
        {
            var tasks = TestTasks.Create();
            var sync = tasks.Find(OperationIds.SyncPrices)!;
            List<string?> raised = [];
            sync.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

            Assert.False(sync.IsPartial);
            sync.IsChecked = true;
            Assert.True(sync.IsPartial);

            raised.Clear();
            tasks.Check(OperationIds.RoundPrices);
            Assert.False(sync.IsPartial);
            Assert.Contains(nameof(TaskItem.IsPartial), raised);
        }

        [Theory]
        [InlineData(OperationIds.SyncPrices)]
        [InlineData(OperationIds.IncreasePrices)]
        public void RoundPrices_RunsWithAnyOfItsTasks(string parent)
        {
            var tasks = TestTasks.Create();

            tasks.Check(OperationIds.RoundPrices);
            Assert.Empty(tasks.Effective);

            tasks.Check(parent);
            Assert.Equal([parent, OperationIds.RoundPrices], tasks.Effective);
        }

        [Theory]
        [InlineData("10", 1.1)]
        [InlineData("110", 1.1)]
        [InlineData(" 15,5 ", 1.155)]
        public void TryParsePercent_Valid(string text, decimal multiplier)
        {
            Assert.True(MarkupEditor.TryParsePercent(text, out _, out var result));
            Assert.Equal(multiplier, result);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("-5")]
        [InlineData(null)]
        public void TryParsePercent_Invalid(string? text) =>
            Assert.False(MarkupEditor.TryParsePercent(text, out _, out _));

        [Fact]
        public void PercentInvalid_OnlyWhenIncreaseSelected()
        {
            var tasks = TestTasks.Create();
            var markup = tasks.Find(OperationIds.IncreasePrices)!;
            var editor = markup.Details!.Editor!;
            var canRunRaised = 0;
            tasks.PropertyChanged += (_, e) => canRunRaised += e.PropertyName == nameof(TaskList.CanRun) ? 1 : 0;

            Assert.False(markup.HasError);
            Assert.True(tasks.CanRun);

            tasks.Check(OperationIds.IncreasePrices);
            Assert.True(markup.HasError);
            Assert.False(tasks.CanRun);
            Assert.True(canRunRaised > 0);

            editor.Value = "10";
            Assert.False(markup.HasError);
            Assert.True(tasks.CanRun);

            editor.Value = "abc";
            tasks.Check(OperationIds.IncreasePrices, false);
            Assert.False(markup.HasError);
        }

        [Fact]
        public async Task PrepareRun_AppliesPercentOnlyForSelectedTask()
        {
            var options = new ProductProcessingOptions();
            var tasks = TestTasks.Create(options);
            tasks.Find(OperationIds.IncreasePrices)!.Details!.Editor!.Value = "10";

            Assert.True(await tasks.PrepareRunAsync());
            Assert.Equal(1, options.PriceIncreaseMultiplier);

            tasks.Check(OperationIds.IncreasePrices);
            Assert.True(await tasks.PrepareRunAsync());
            Assert.Equal(1.1m, options.PriceIncreaseMultiplier);
        }
    }
}
