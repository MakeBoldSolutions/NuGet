using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.TaskListProcessor.Utilities;

namespace TaskListProcessing.Tests;

[TestClass]
public sealed class ConcurrentResultCollectionTests
{
    [TestMethod]
    public async Task SnapshotRetainsEveryCompletedAddWhileOtherThreadsReadIt()
    {
        // Progress reporting reads snapshots while workers add telemetry. After workers finish,
        // even a cached snapshot must contain every item; a lost invalidation stays stale forever.
        for (var round = 0; round < 20; round++)
        {
            using var collection = new ConcurrentResultCollection<int>();
            using var start = new ManualResetEventSlim();
            var writers = Enumerable.Range(0, 4).Select(writer => Task.Run(() =>
            {
                start.Wait();
                for (var item = 0; item < 300; item++) collection.Add(writer * 300 + item);
            })).ToArray();
            var writing = Task.WhenAll(writers);
            var reader = Task.Run(() =>
            {
                start.Set();
                while (!writing.IsCompleted) _ = collection.GetSnapshot();
            });
            await Task.WhenAll(writing, reader);
            Assert.AreEqual(1200, collection.GetSnapshot().Count, $"Round {round}: the cached snapshot lost an add.");
            Assert.AreEqual(1200, collection.GetSnapshot().Distinct().Count());
        }
    }
}
