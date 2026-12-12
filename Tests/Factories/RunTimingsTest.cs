using Business.Pipeline;

namespace Tests.Factories
{
    public class RunTimingsTest
    {
        // Иначе поиск товара и ожидание ответа приписывались бы задаче, которая спросила первой.
        [Fact]
        public void NestedStage_IsNotCountedInOuter()
        {
            var timings = new RunTimings();

            timings.Measure("task", () => timings.Measure("search", () => Thread.Sleep(200)));

            Assert.True(timings.Stages["search"] >= TimeSpan.FromMilliseconds(150));
            Assert.True(timings.Stages["task"] < timings.Stages["search"] / 2);
        }

        [Fact]
        public void FailedStage_IsCounted()
        {
            var timings = new RunTimings();

            Assert.Throws<InvalidOperationException>(() => timings.Measure("task", () => throw new InvalidOperationException()));

            Assert.Contains("task", timings.Stages.Keys);
        }
    }
}
