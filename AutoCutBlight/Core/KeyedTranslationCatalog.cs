using System.Collections.Concurrent;

namespace AutoCutBlight.Core {
  /// <summary>
  /// Thread-safe keyed translation catalog that resolves, loads, and caches
  /// language files on demand, defaulting to English when no matching
  /// language file exists.
  /// </summary>
  public sealed class KeyedTranslationCatalog {
    private readonly Lock stateUpdateLock = new();
    private CatalogState currentState = new(null);

    /// <summary>
    /// Configures the <c>Languages</c> root directory and resets cached
    /// lookups if the path changed.
    /// </summary>
    /// <param name="languagesRootDir">
    /// Path to the <c>Languages</c> directory.
    /// </param>
    public void SetLanguagesRootDir(string? languagesRootDir) {
      lock (stateUpdateLock) {
        if (
          string.Equals(
            currentState.LanguagesRootDir,
            languagesRootDir,
            StringComparison.OrdinalIgnoreCase
          )
        ) {
          return;
        }
        Volatile.Write(ref currentState, new CatalogState(languagesRootDir));
      }
    }

    /// <summary>
    /// Resolves and formats a translation key for the given active language,
    /// falling back to the English language file when missing.
    /// </summary>
    /// <param name="key">Translation key.</param>
    /// <param name="activeLanguageFolderName">
    /// Active in-game language folder name.
    /// </param>
    /// <param name="legacyLanguageFolderName">
    /// Optional legacy language folder name.
    /// </param>
    /// <param name="args">Optional format arguments.</param>
    /// <returns>Resolved and formatted translation string.</returns>
    public string Translate(
      string key,
      string? activeLanguageFolderName,
      string? legacyLanguageFolderName = null,
      params object?[]? args
    ) {
      if (string.IsNullOrEmpty(key)) {
        return string.Empty;
      }

      CatalogState state = Volatile.Read(ref currentState);
      IReadOnlyDictionary<string, string>? activeEntries = null;
      IReadOnlyDictionary<string, string>? defaultEntries = null;

      if (!string.IsNullOrWhiteSpace(state.LanguagesRootDir)) {
        string? selectedFile = state.GetOrResolveFilePath(
          activeLanguageFolderName,
          legacyLanguageFolderName
        );
        if (selectedFile != null) {
          activeEntries = state.GetOrLoadEntries(selectedFile);
        }

        string? englishFile = state.GetOrResolveDefaultFilePath();
        if (englishFile != null) {
          defaultEntries = string.Equals(
            selectedFile,
            englishFile,
            StringComparison.OrdinalIgnoreCase
          )
            ? activeEntries
            : state.GetOrLoadEntries(englishFile);
        }
      }

      string template = AutoCutBlightLocalizationLogic.ResolveTemplate(
        key,
        activeEntries,
        defaultEntries
      );
      return AutoCutBlightLocalizationLogic.FormatText(template, args);
    }

    private sealed class CatalogState {
      private static readonly StringComparer IgnoreCase =
        StringComparer.OrdinalIgnoreCase;

      private readonly ConcurrentDictionary<LanguageLookupKey, string?>
        resolvedPathCache = new();

      private readonly ConcurrentDictionary<
        string,
        IReadOnlyDictionary<string, string>
      > fileCache = new(IgnoreCase);

      private readonly Lazy<string?> defaultFilePath;

      public string? LanguagesRootDir { get; }

      public CatalogState(string? languagesRootDir) {
        LanguagesRootDir = languagesRootDir;
        defaultFilePath = new Lazy<string?>(
          () => AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
            LanguagesRootDir,
            AutoCutBlightLocalizationLogic.DefaultLanguageFolderName
          ),
          LazyThreadSafetyMode.ExecutionAndPublication
        );
      }

      public string? GetOrResolveDefaultFilePath() {
        return defaultFilePath.Value;
      }

      public string? GetOrResolveFilePath(
        string? activeLanguageFolderName,
        string? legacyLanguageFolderName
      ) {
        LanguageLookupKey lookupKey = new(
          activeLanguageFolderName ?? string.Empty,
          legacyLanguageFolderName ?? string.Empty
        );
        return resolvedPathCache.GetOrAdd(
          lookupKey,
          (key, rootDir) =>
            AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
              rootDir,
              key.Active,
              key.Legacy
            ),
          LanguagesRootDir
        );
      }

      public IReadOnlyDictionary<string, string> GetOrLoadEntries(
        string filePath
      ) {
        return fileCache.GetOrAdd(
          filePath,
          static path =>
            AutoCutBlightLocalizationLogic.TryLoadKeyedFile(path)
        );
      }
    }

    private readonly struct LanguageLookupKey :
      IEquatable<LanguageLookupKey> {
      public string Active { get; }
      public string Legacy { get; }

      public LanguageLookupKey(string active, string legacy) {
        Active = active;
        Legacy = legacy;
      }

      public bool Equals(LanguageLookupKey other) {
        return string.Equals(
          Active,
          other.Active,
          StringComparison.OrdinalIgnoreCase
        ) && string.Equals(
          Legacy,
          other.Legacy,
          StringComparison.OrdinalIgnoreCase
        );
      }

      public override bool Equals(object? obj) {
        return obj is LanguageLookupKey other && Equals(other);
      }

      public override int GetHashCode() {
        HashCode hash = new();
        hash.Add(Active, StringComparer.OrdinalIgnoreCase);
        hash.Add(Legacy, StringComparer.OrdinalIgnoreCase);
        return hash.ToHashCode();
      }
    }
  }
}
