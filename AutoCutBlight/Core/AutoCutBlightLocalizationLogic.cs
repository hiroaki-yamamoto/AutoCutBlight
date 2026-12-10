using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace AutoCutBlight.Core {
  /// <summary>
  /// Resolves keyed localization files and translation strings with fallback
  /// to English when a language file for the active game language is missing.
  /// </summary>
  public static class AutoCutBlightLocalizationLogic {
    /// <summary>
    /// Default fallback language folder name.
    /// </summary>
    public const string DefaultLanguageFolderName = "English";

    /// <summary>
    /// Subdirectory containing keyed XML translation files.
    /// </summary>
    public const string KeyedFolderName = "Keyed";

    /// <summary>
    /// Standard RimWorld languages root directory name.
    /// </summary>
    public const string LanguagesFolderName = "Languages";

    /// <summary>
    /// Default keyed translation file name for this mod.
    /// </summary>
    public const string DefaultKeyedFileName = "AutoCutBlight.xml";

    private static readonly IReadOnlyDictionary<string, string>
      EmptyTranslations = FrozenDictionary<string, string>.Empty;

    private static readonly SearchValues<char> InvalidPathSegmentChars =
      SearchValues.Create(['/', '\\', ':']);

    /// <summary>
    /// Resolves the <c>Languages</c> directory path from an explicit mod root
    /// or by walking up from an assembly file path.
    /// </summary>
    /// <param name="modRootDir">Mod root directory, if known.</param>
    /// <param name="assemblyLocation">Assembly path fallback.</param>
    /// <returns>
    /// Resolved <c>Languages</c> directory path, or <c>null</c> if not found.
    /// </returns>
    public static string? ResolveLanguagesRootDir(
      string? modRootDir,
      string? assemblyLocation
    ) {
      if (!string.IsNullOrWhiteSpace(modRootDir)) {
        string candidate = Path.Combine(modRootDir, LanguagesFolderName);
        if (Directory.Exists(candidate)) {
          return candidate;
        }
      }

      if (string.IsNullOrWhiteSpace(assemblyLocation)) {
        return null;
      }

      DirectoryInfo? current = Directory.GetParent(assemblyLocation);
      for (int depth = 0; depth <= 5 && current != null; depth++) {
        string candidate = Path.Combine(
          current.FullName,
          LanguagesFolderName
        );
        if (Directory.Exists(candidate)) {
          return candidate;
        }
        current = current.Parent;
      }

      return null;
    }

    /// <summary>
    /// Resolves the path to the keyed language file for the active language,
    /// falling back to English if no matching language file is found.
    /// </summary>
    /// <param name="languagesRootDir">
    /// Path to the mod's <c>Languages</c> directory.
    /// </param>
    /// <param name="activeLanguageFolderName">
    /// Folder name of the active in-game language.
    /// </param>
    /// <param name="legacyLanguageFolderName">
    /// Optional legacy folder name of the active in-game language.
    /// </param>
    /// <param name="fileName">Keyed XML file name.</param>
    /// <returns>
    /// Path to the selected language file, or <c>null</c> if neither the
    /// active language file nor the English default file exists.
    /// </returns>
    public static string? ResolveLanguageFilePath(
      string? languagesRootDir,
      string? activeLanguageFolderName,
      string? legacyLanguageFolderName = null,
      string fileName = DefaultKeyedFileName
    ) {
      if (
        string.IsNullOrWhiteSpace(languagesRootDir)
        || !Directory.Exists(languagesRootDir)
        || !IsValidPathSegment(fileName)
      ) {
        return null;
      }

      string? activePath = TryBuildExistingFilePath(
        languagesRootDir,
        activeLanguageFolderName,
        fileName
      );
      if (activePath != null) {
        return activePath;
      }

      if (
        !string.Equals(
          legacyLanguageFolderName,
          activeLanguageFolderName,
          StringComparison.OrdinalIgnoreCase
        )
      ) {
        string? legacyPath = TryBuildExistingFilePath(
          languagesRootDir,
          legacyLanguageFolderName,
          fileName
        );
        if (legacyPath != null) {
          return legacyPath;
        }
      }

      return TryBuildExistingFilePath(
        languagesRootDir,
        DefaultLanguageFolderName,
        fileName
      );
    }

    /// <summary>
    /// Parses keyed translation entries from a RimWorld <c>LanguageData</c>
    /// XML document into an immutable read-only dictionary.
    /// </summary>
    /// <param name="xmlContent">Raw XML document string.</param>
    /// <returns>Dictionary mapping translation keys to templates.</returns>
    public static IReadOnlyDictionary<string, string> ParseKeyedXml(
      string? xmlContent
    ) {
      if (string.IsNullOrWhiteSpace(xmlContent)) {
        return EmptyTranslations;
      }

      XDocument doc = XDocument.Parse(xmlContent);
      XElement? root = doc.Root;
      if (
        root == null
        || !string.Equals(
          root.Name.LocalName,
          "LanguageData",
          StringComparison.OrdinalIgnoreCase
        )
      ) {
        return EmptyTranslations;
      }

      Dictionary<string, string> entries = new(StringComparer.Ordinal);
      foreach (XElement child in root.Elements()) {
        entries[child.Name.LocalName] = child.Value;
      }
      return entries.Count == 0
        ? EmptyTranslations
        : entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>
    /// Loads keyed translations from <paramref name="filePath"/>, returning
    /// an empty dictionary if the file is missing or invalid XML.
    /// </summary>
    /// <param name="filePath">Path to a keyed XML translation file.</param>
    /// <returns>Dictionary mapping translation keys to templates.</returns>
    public static IReadOnlyDictionary<string, string> TryLoadKeyedFile(
      string? filePath
    ) {
      if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) {
        return EmptyTranslations;
      }

      try {
        string content = File.ReadAllText(filePath);
        return ParseKeyedXml(content);
      } catch (IOException) {
        return EmptyTranslations;
      } catch (UnauthorizedAccessException) {
        return EmptyTranslations;
      } catch (XmlException) {
        return EmptyTranslations;
      }
    }

    /// <summary>
    /// Resolves a translation template from active translations with fallback
    /// to English default translations and finally the key itself.
    /// </summary>
    /// <param name="key">Translation key.</param>
    /// <param name="activeTranslations">Active language entries.</param>
    /// <param name="defaultTranslations">English default entries.</param>
    /// <returns>Resolved translation template.</returns>
    public static string ResolveTemplate(
      string key,
      IReadOnlyDictionary<string, string>? activeTranslations,
      IReadOnlyDictionary<string, string>? defaultTranslations
    ) {
      if (string.IsNullOrEmpty(key)) {
        return string.Empty;
      }

      if (
        activeTranslations != null
        && activeTranslations.TryGetValue(key, out string? activeValue)
        && !string.IsNullOrEmpty(activeValue)
      ) {
        return activeValue;
      }

      if (
        defaultTranslations != null
        && !ReferenceEquals(defaultTranslations, activeTranslations)
        && defaultTranslations.TryGetValue(key, out string? defaultValue)
        && !string.IsNullOrEmpty(defaultValue)
      ) {
        return defaultValue;
      }

      return key;
    }

    /// <summary>
    /// Formats a translation template safely with optional arguments.
    /// </summary>
    /// <param name="template">Translation template string.</param>
    /// <param name="args">Optional format arguments.</param>
    /// <returns>Formatted translation string.</returns>
    public static string FormatText(string template, params object?[]? args) {
      if (args == null || args.Length == 0) {
        return template;
      }

      try {
        return string.Format(CultureInfo.InvariantCulture, template, args);
      } catch (FormatException) {
        return template;
      }
    }

    private static string? TryBuildExistingFilePath(
      string languagesRootDir,
      string? languageFolderName,
      string fileName
    ) {
      if (!IsValidPathSegment(languageFolderName)) {
        return null;
      }

      string candidate = Path.Combine(
        languagesRootDir,
        languageFolderName!,
        KeyedFolderName,
        fileName
      );
      return File.Exists(candidate) ? candidate : null;
    }

    private static bool IsValidPathSegment(string? segment) {
      if (string.IsNullOrWhiteSpace(segment)) {
        return false;
      }

      ReadOnlySpan<char> trimmed = segment.AsSpan().Trim();
      if (trimmed.SequenceEqual(".") || trimmed.SequenceEqual("..")) {
        return false;
      }

      return segment.AsSpan().IndexOfAny(InvalidPathSegmentChars) < 0;
    }
  }
}
