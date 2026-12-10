using AutoCutBlight.Core;
using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Resolves localized strings for AutoCutBlight, falling back to the
  /// English language file when no translation exists for the active game
  /// language.
  /// </summary>
  public static class AutoCutBlightLocalization {
    private static readonly Lock InitLock = new();
    private static readonly KeyedTranslationCatalog Catalog = new();
    private static bool initialized;

    /// <summary>
    /// Initializes localization using the mod's root directory so keyed
    /// fallback files under <c>Languages/</c> can be resolved.
    /// </summary>
    /// <param name="modRootDir">RimWorld mod root directory.</param>
    public static void Initialize(string? modRootDir) {
      string? languagesRoot =
        AutoCutBlightLocalizationLogic.ResolveLanguagesRootDir(
          modRootDir,
          typeof(AutoCutBlightLocalization).Assembly.Location
        );
      lock (InitLock) {
        Catalog.SetLanguagesRootDir(languagesRoot);
        Volatile.Write(ref initialized, true);
      }
    }

    /// <summary>
    /// Translates <paramref name="key"/> using the active RimWorld language,
    /// falling back to the English language file when unavailable.
    /// </summary>
    /// <param name="key">Translation key.</param>
    /// <returns>Translated <see cref="TaggedString"/>.</returns>
    public static TaggedString Translate(string key) {
      if (string.IsNullOrEmpty(key)) {
        return TaggedString.Empty;
      }

      LoadedLanguage? activeLanguage = LanguageDatabase.activeLanguage;
      if (
        activeLanguage != null
        && activeLanguage.HaveTextForKey(key, allowPlaceholders: false)
      ) {
        return Translator.Translate(key);
      }

      return TranslateFallback(key, activeLanguage, null);
    }

    /// <summary>
    /// Translates and formats <paramref name="key"/> with one argument,
    /// falling back to the English language file when unavailable.
    /// </summary>
    /// <param name="key">Translation key.</param>
    /// <param name="arg1">First format argument.</param>
    /// <returns>Translated and formatted <see cref="TaggedString"/>.</returns>
    public static TaggedString Translate(string key, NamedArgument arg1) {
      if (string.IsNullOrEmpty(key)) {
        return TaggedString.Empty;
      }

      LoadedLanguage? activeLanguage = LanguageDatabase.activeLanguage;
      if (
        activeLanguage != null
        && activeLanguage.HaveTextForKey(key, allowPlaceholders: false)
      ) {
        return TranslatorFormattedStringExtensions.Translate(key, arg1);
      }

      return TranslateFallback(key, activeLanguage, [arg1.arg]);
    }

    /// <summary>
    /// Translates and formats <paramref name="key"/> with arguments, falling
    /// back to the English language file when unavailable.
    /// </summary>
    /// <param name="key">Translation key.</param>
    /// <param name="args">Format arguments.</param>
    /// <returns>Translated and formatted <see cref="TaggedString"/>.</returns>
    public static TaggedString Translate(
      string key,
      params NamedArgument[] args
    ) {
      if (args == null || args.Length == 0) {
        return Translate(key);
      }

      if (string.IsNullOrEmpty(key)) {
        return TaggedString.Empty;
      }

      LoadedLanguage? activeLanguage = LanguageDatabase.activeLanguage;
      if (
        activeLanguage != null
        && activeLanguage.HaveTextForKey(key, allowPlaceholders: false)
      ) {
        return TranslatorFormattedStringExtensions.Translate(key, args);
      }

      return TranslateFallback(key, activeLanguage, ExtractRawArgs(args));
    }

    private static TaggedString TranslateFallback(
      string key,
      LoadedLanguage? activeLanguage,
      object?[]? rawArgs
    ) {
      EnsureInitialized();

      string resolved = Catalog.Translate(
        key,
        activeLanguage?.folderName,
        activeLanguage?.LegacyFolderName,
        rawArgs
      );

      if (
        string.Equals(resolved, key, StringComparison.Ordinal)
        && TryGetFromDefaultLanguage(key, rawArgs, out string defaultText)
      ) {
        return new TaggedString(defaultText);
      }

      return new TaggedString(resolved);
    }

    private static void EnsureInitialized() {
      if (Volatile.Read(ref initialized)) {
        return;
      }

      lock (InitLock) {
        if (initialized) {
          return;
        }
        string? languagesRoot =
          AutoCutBlightLocalizationLogic.ResolveLanguagesRootDir(
            null,
            typeof(AutoCutBlightLocalization).Assembly.Location
          );
        Catalog.SetLanguagesRootDir(languagesRoot);
        Volatile.Write(ref initialized, true);
      }
    }

    private static object?[] ExtractRawArgs(NamedArgument[] args) {
      object?[] raw = new object?[args.Length];
      for (int i = 0; i < args.Length; i++) {
        raw[i] = args[i].arg;
      }
      return raw;
    }

    private static bool TryGetFromDefaultLanguage(
      string key,
      object?[]? rawArgs,
      out string formatted
    ) {
      LoadedLanguage? defaultLanguage = LanguageDatabase.defaultLanguage;
      if (
        defaultLanguage != null
        && defaultLanguage.HaveTextForKey(key, allowPlaceholders: false)
        && defaultLanguage.TryGetTextFromKey(key, out TaggedString text)
      ) {
        formatted = AutoCutBlightLocalizationLogic.FormatText(
          text.RawText,
          rawArgs
        );
        return true;
      }

      formatted = key;
      return false;
    }
  }
}
