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

      Assert.False(tracker.HasDue(currentTick: 109, delayTicks: 10));
      tracker.CollectDue(currentTick: 109, delayTicks: 10, due);
      Assert.Empty(due);

      Assert.True(tracker.HasDue(currentTick: 110, delayTicks: 10));
      tracker.CollectDue(currentTick: 110, delayTicks: 10, due);
      Assert.Equal([1], due);
    }

    [Fact]
    public void CollectDue_AppliesDynamicDelayChangesImmediately() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(1, spawnTick: 1000);
      List<int> due = new();

      tracker.CollectDue(currentTick: 1050, delayTicks: 100, due);
      Assert.Empty(due);

      tracker.CollectDue(currentTick: 1050, delayTicks: 50, due);
      Assert.Equal([1], due);

      tracker.CollectDue(currentTick: 1050, delayTicks: 200, due);
      Assert.Empty(due);
    }

    [Fact]
    public void CollectDue_MultiBucketOrder_MaintainsAccurateMinSpawnTick() {
      BlightDelayTracker<int> tracker = new();
      tracker.Record(1, spawnTick: 300);
      tracker.Record(2, spawnTick: 100);
      tracker.Record(3, spawnTick: 200);
      tracker.Record(4, spawnTick: 100);
      List<int> due = new();

      Assert.False(tracker.HasDue(currentTick: 109, delayTicks: 10));
      Assert.True(tracker.HasDue(currentTick: 110, delayTicks: 10));

      tracker.CollectDue(currentTick: 205, delayTicks: 10, due);
      Assert.Equal(2, due.Count);
      Assert.Contains(2, due);
      Assert.Contains(4, due);

      // Removing all earliest-bucket items advances minSpawnTick to 200.
      Assert.True(tracker.TryRemove(2, out int tick2));
      Assert.Equal(100, tick2);
      Assert.True(tracker.Remove(4));
      Assert.False(tracker.HasDue(currentTick: 209, delayTicks: 10));
      Assert.True(tracker.HasDue(currentTick: 210, delayTicks: 10));

      // Moving key 3 to an earlier tick updates minSpawnTick to 50.
      tracker.Record(3, spawnTick: 50, overwriteExisting: true);
      Assert.True(tracker.HasDue(currentTick: 60, delayTicks: 10));
      tracker.CollectDue(currentTick: 60, delayTicks: 10, due);
      Assert.Equal([3], due);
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

      BlightDelayTracker<int> second = new();
      second.Record(3, 30);
      second.AddEntriesTo(snapshot);
      Assert.Equal(2, snapshot.Count);
      Assert.Equal(30, snapshot[3]);

      tracker.ReplaceAll(new Dictionary<int, int> {
        { 10, 100 },
        { 11, 200 }
      });
      Assert.Equal(2, tracker.Count);
      Assert.True(tracker.TryGetSpawnTick(10, out int t10));
      Assert.Equal(100, t10);
      Assert.True(tracker.HasDue(currentTick: 110, delayTicks: 10));
      Assert.False(tracker.HasDue(currentTick: 109, delayTicks: 10));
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
            _ = tracker.HasDue(i + 10, 10);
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
