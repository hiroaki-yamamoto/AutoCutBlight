namespace AutoCutBlight.Core {
  /// <summary>
  /// Thread-safe tracker mapping active blight keys to their occurrence ticks
  /// and evaluating which entries have reached the configured cut delay.
  /// Maintains tick-ordered buckets so <see cref="HasDue"/> runs in O(1) time
  /// and <see cref="CollectDue"/> visits only due entries (O(K)).
  /// </summary>
  /// <typeparam name="TKey">Non-null key identifying a blight.</typeparam>
  public sealed class BlightDelayTracker<TKey> where TKey : notnull {
    private readonly Lock syncLock = new();
    private readonly Dictionary<TKey, int> spawnTicks = new();
    private readonly SortedDictionary<int, HashSet<TKey>> tickBuckets = new();
    private int minSpawnTick;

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
    /// Checks in O(1) time whether at least one tracked entry has reached
    /// <paramref name="delayTicks"/> as of <paramref name="currentTick"/>.
    /// </summary>
    /// <param name="currentTick">Current game tick.</param>
    /// <param name="delayTicks">Required delay in game ticks.</param>
    /// <returns><c>true</c> if any tracked entry is due.</returns>
    public bool HasDue(int currentTick, int delayTicks) {
      lock (syncLock) {
        return spawnTicks.Count > 0
          && (long)currentTick - minSpawnTick >= delayTicks;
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
        if (spawnTicks.TryGetValue(key, out int existingTick)) {
          if (!overwriteExisting || existingTick == spawnTick) {
            return;
          }
          RemoveFromBucketLocked(existingTick, key);
        }

        spawnTicks[key] = spawnTick;
        AddToBucketLocked(spawnTick, key);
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
        if (!spawnTicks.Remove(key, out int existingTick)) {
          return false;
        }
        RemoveFromBucketLocked(existingTick, key);
        return true;
      }
    }

    /// <summary>
    /// Removes a blight entry and returns its recorded occurrence tick.
    /// </summary>
    /// <param name="key">Blight identifier to remove.</param>
    /// <param name="spawnTick">Recorded occurrence tick if found.</param>
    /// <returns><c>true</c> if the entry existed and was removed.</returns>
    public bool TryRemove(TKey key, out int spawnTick) {
      if (key is null) {
        spawnTick = 0;
        return false;
      }
      lock (syncLock) {
        if (!spawnTicks.Remove(key, out spawnTick)) {
          return false;
        }
        RemoveFromBucketLocked(spawnTick, key);
        return true;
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
    /// <paramref name="delayTicks"/>. Runs in O(1) when nothing is due and
    /// O(K) for K due entries.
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
        if (
          spawnTicks.Count == 0
          || (long)currentTick - minSpawnTick < delayTicks
        ) {
          return;
        }

        long maxDueTick = (long)currentTick - delayTicks;
        foreach (KeyValuePair<int, HashSet<TKey>> bucket in tickBuckets) {
          if (bucket.Key > maxDueTick) {
            break;
          }
          foreach (TKey key in bucket.Value) {
            dueResults.Add(key);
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
    /// Copies all tracked entries into <paramref name="destination"/>,
    /// replacing any previous contents.
    /// </summary>
    /// <param name="destination">Dictionary to populate.</param>
    public void CopyEntriesTo(Dictionary<TKey, int> destination) {
      ArgumentNullException.ThrowIfNull(destination);
      destination.Clear();
      AddEntriesTo(destination);
    }

    /// <summary>
    /// Merges all tracked entries into <paramref name="destination"/> without
    /// clearing existing keys.
    /// </summary>
    /// <param name="destination">Dictionary to merge entries into.</param>
    public void AddEntriesTo(Dictionary<TKey, int> destination) {
      ArgumentNullException.ThrowIfNull(destination);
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
        tickBuckets.Clear();
        minSpawnTick = 0;
        foreach (KeyValuePair<TKey, int> entry in entries) {
          if (entry.Key is null) {
            continue;
          }
          if (spawnTicks.TryGetValue(entry.Key, out int existingTick)) {
            if (existingTick == entry.Value) {
              continue;
            }
            RemoveFromBucketLocked(existingTick, entry.Key);
          }
          spawnTicks[entry.Key] = entry.Value;
          AddToBucketLocked(entry.Value, entry.Key);
        }
      }
    }

    /// <summary>
    /// Removes all tracked entries.
    /// </summary>
    public void Clear() {
      lock (syncLock) {
        spawnTicks.Clear();
        tickBuckets.Clear();
        minSpawnTick = 0;
      }
    }

    private void AddToBucketLocked(int spawnTick, TKey key) {
      bool wasEmpty = tickBuckets.Count == 0;
      if (!tickBuckets.TryGetValue(spawnTick, out HashSet<TKey>? bucket)) {
        bucket = new HashSet<TKey>();
        tickBuckets[spawnTick] = bucket;
      }
      bucket.Add(key);

      if (wasEmpty || spawnTick < minSpawnTick) {
        minSpawnTick = spawnTick;
      }
    }

    private void RemoveFromBucketLocked(int spawnTick, TKey key) {
      if (!tickBuckets.TryGetValue(spawnTick, out HashSet<TKey>? bucket)) {
        return;
      }
      bucket.Remove(key);
      if (bucket.Count > 0) {
        return;
      }

      tickBuckets.Remove(spawnTick);
      if (spawnTick == minSpawnTick) {
        RefreshMinSpawnTickLocked();
      }
    }

    private void RefreshMinSpawnTickLocked() {
      if (tickBuckets.Count == 0) {
        minSpawnTick = 0;
        return;
      }

      using SortedDictionary<int, HashSet<TKey>>.KeyCollection.Enumerator
        enumerator = tickBuckets.Keys.GetEnumerator();
      if (enumerator.MoveNext()) {
        minSpawnTick = enumerator.Current;
      }
    }
  }
}
