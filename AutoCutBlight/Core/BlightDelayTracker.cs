using System;
using System.Collections.Generic;
using System.Threading;

namespace AutoCutBlight.Core {
  /// <summary>
  /// Thread-safe tracker mapping active blight keys to their occurrence ticks
  /// and evaluating which entries have reached the configured cut delay.
  /// </summary>
  /// <typeparam name="TKey">Non-null key identifying a blight.</typeparam>
  public sealed class BlightDelayTracker<TKey> where TKey : notnull {
    private readonly Lock syncLock = new();
    private readonly Dictionary<TKey, int> spawnTicks = new();

    /// <summary>
    /// Gets the number of currently tracked blight entries.
    /// </summary>
    public int Count {
      get {
        lock (syncLock) {
          return spawnTicks.Count;
        }
      }
    }

    /// <summary>
    /// Records a blight occurrence tick.
    /// </summary>
    /// <param name="key">Blight identifier.</param>
    /// <param name="spawnTick">Game tick when the blight occurred.</param>
    /// <param name="overwriteExisting">
    /// If <c>true</c>, replaces an existing baseline tick; otherwise keeps
    /// the previously recorded tick when already tracked.
    /// </param>
    public void Record(
      TKey key,
      int spawnTick,
      bool overwriteExisting = true
    ) {
      ArgumentNullException.ThrowIfNull(key);
      lock (syncLock) {
        if (overwriteExisting) {
          spawnTicks[key] = spawnTick;
        } else {
          spawnTicks.TryAdd(key, spawnTick);
        }
      }
    }

    /// <summary>
    /// Removes a blight entry from tracking.
    /// </summary>
    /// <param name="key">Blight identifier to remove.</param>
    /// <returns><c>true</c> if the entry existed and was removed.</returns>
    public bool Remove(TKey key) {
      if (key is null) {
        return false;
      }
      lock (syncLock) {
        return spawnTicks.Remove(key);
      }
    }

    /// <summary>
    /// Attempts to retrieve the recorded occurrence tick for a blight.
    /// </summary>
    /// <param name="key">Blight identifier.</param>
    /// <param name="spawnTick">Recorded occurrence tick if found.</param>
    /// <returns><c>true</c> if the key is tracked.</returns>
    public bool TryGetSpawnTick(TKey key, out int spawnTick) {
      if (key is null) {
        spawnTick = 0;
        return false;
      }
      lock (syncLock) {
        return spawnTicks.TryGetValue(key, out spawnTick);
      }
    }

    /// <summary>
    /// Populates <paramref name="dueResults"/> with all tracked keys whose
    /// elapsed ticks since occurrence are at least
    /// <paramref name="delayTicks"/>.
    /// </summary>
    /// <param name="currentTick">Current game tick.</param>
    /// <param name="delayTicks">Required delay in game ticks.</param>
    /// <param name="dueResults">
    /// Caller-supplied list cleared and filled with due keys.
    /// </param>
    public void CollectDue(
      int currentTick,
      int delayTicks,
      List<TKey> dueResults
    ) {
      ArgumentNullException.ThrowIfNull(dueResults);
      dueResults.Clear();

      lock (syncLock) {
        if (spawnTicks.Count == 0) {
          return;
        }
        foreach (KeyValuePair<TKey, int> entry in spawnTicks) {
          long elapsed = (long)currentTick - entry.Value;
          if (elapsed >= delayTicks) {
            dueResults.Add(entry.Key);
          }
        }
      }
    }

    /// <summary>
    /// Populates <paramref name="keysBuffer"/> with a snapshot of all tracked
    /// keys so callers can validate entries safely outside the lock.
    /// </summary>
    /// <param name="keysBuffer">
    /// Caller-supplied list cleared and filled with all tracked keys.
    /// </param>
    public void CopyKeysTo(List<TKey> keysBuffer) {
      ArgumentNullException.ThrowIfNull(keysBuffer);
      keysBuffer.Clear();
      lock (syncLock) {
        foreach (TKey key in spawnTicks.Keys) {
          keysBuffer.Add(key);
        }
      }
    }

    /// <summary>
    /// Copies all tracked entries into <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">Dictionary to populate.</param>
    public void CopyEntriesTo(Dictionary<TKey, int> destination) {
      ArgumentNullException.ThrowIfNull(destination);
      destination.Clear();
      lock (syncLock) {
        foreach (KeyValuePair<TKey, int> entry in spawnTicks) {
          destination[entry.Key] = entry.Value;
        }
      }
    }

    /// <summary>
    /// Replaces all tracked entries with <paramref name="entries"/>.
    /// </summary>
    /// <param name="entries">Entries to load into the tracker.</param>
    public void ReplaceAll(IEnumerable<KeyValuePair<TKey, int>> entries) {
      ArgumentNullException.ThrowIfNull(entries);
      lock (syncLock) {
        spawnTicks.Clear();
        foreach (KeyValuePair<TKey, int> entry in entries) {
          if (entry.Key is not null) {
            spawnTicks[entry.Key] = entry.Value;
          }
        }
      }
    }

    /// <summary>
    /// Removes all tracked entries.
    /// </summary>
    public void Clear() {
      lock (syncLock) {
        spawnTicks.Clear();
      }
    }
  }
}
