using System.Collections.Generic;
using System.Threading.Tasks;
using AutoCutBlight.Core;
using Xunit;

namespace AutoCutBlight.Tests {
  /// <summary>
  /// Unit tests for <see cref="BlightDelayTracker{TKey}"/>.
  /// </summary>
  public sealed class BlightDelayTrackerTests {
    [Fact]
    public void CollectDue_RespectsExactTickBoundary() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(1, spawnTick: 100);
      List<int> due = new();

      tracker.CollectDue(currentTick: 109, delayTicks: 10, due);
      Assert.Empty(due);

      tracker.CollectDue(currentTick: 110, delayTicks: 10, due);
      Assert.Equal(new[] { 1 }, due);
    }

    [Fact]
    public void CollectDue_AppliesDynamicDelayChangesImmediately() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(1, spawnTick: 1000);
      List<int> due = new();

      tracker.CollectDue(currentTick: 1050, delayTicks: 100, due);
      Assert.Empty(due);

      tracker.CollectDue(currentTick: 1050, delayTicks: 50, due);
      Assert.Equal(new[] { 1 }, due);

      tracker.CollectDue(currentTick: 1050, delayTicks: 200, due);
      Assert.Empty(due);
    }

    [Fact]
    public void Record_WhenOverwriteFalse_PreservesBaselineTick() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(42, spawnTick: 200);
      tracker.Record(42, spawnTick: 500, overwriteExisting: false);

      Assert.True(tracker.TryGetSpawnTick(42, out int tick));
      Assert.Equal(200, tick);

      tracker.Record(42, spawnTick: 500, overwriteExisting: true);
      Assert.True(tracker.TryGetSpawnTick(42, out int updatedTick));
      Assert.Equal(500, updatedTick);
    }

    [Fact]
    public void RemoveAndReplaceAll_ManageEntriesCorrectly() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(1, 10);
      tracker.Record(2, 20);
      Assert.True(tracker.Remove(1));
      Assert.False(tracker.Remove(1));
      Assert.Equal(1, tracker.Count);

      Dictionary<int, int> snapshot = new();
      tracker.CopyEntriesTo(snapshot);
      Assert.Single(snapshot);
      Assert.Equal(20, snapshot[2]);

      tracker.ReplaceAll(new Dictionary<int, int> {
        { 10, 100 },
        { 11, 200 }
      });
      Assert.Equal(2, tracker.Count);
      Assert.True(tracker.TryGetSpawnTick(10, out int t10));
      Assert.Equal(100, t10);
    }

    [Fact]
    public async Task ConcurrentAccess_RemainsThreadSafe() {
      BlightDelayTracker<int> tracker = new();
      const int workers = 8;
      const int itemsPerWorker = 500;

      Task[] tasks = new Task[workers];
      for (int w = 0; w < workers; w++) {
        int workerId = w;
        tasks[w] = Task.Run(() => {
          List<int> localDue = new();
          for (int i = 0; i < itemsPerWorker; i++) {
            int key = (workerId * itemsPerWorker) + i;
            tracker.Record(key, i);
            tracker.CollectDue(i + 10, 10, localDue);
            if (i % 3 == 0) {
              tracker.Remove(key);
            }
          }
        });
      }

      await Task.WhenAll(tasks);

      int expectedRemaining = 0;
      for (int i = 0; i < itemsPerWorker; i++) {
        if (i % 3 != 0) {
          expectedRemaining += workers;
        }
      }
      Assert.Equal(expectedRemaining, tracker.Count);
    }
  }
}
