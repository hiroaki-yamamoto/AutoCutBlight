using AutoCutBlight.Core;
using Xunit;

namespace AutoCutBlight.Tests {
  /// <summary>
  /// Unit tests for <see cref="AutoCutBlightLocalizationLogic"/> and
  /// <see cref="KeyedTranslationCatalog"/>.
  /// </summary>
  public sealed class AutoCutBlightLocalizationLogicTests : IDisposable {
    private readonly string tempRoot;
    private readonly string languagesDir;

    /// <summary>
    /// Initializes an isolated temporary language directory for testing.
    /// </summary>
    public AutoCutBlightLocalizationLogicTests() {
      tempRoot = Path.Combine(
        Path.GetTempPath(),
        "AutoCutBlightTests_" + Guid.NewGuid().ToString("N")
      );
      languagesDir = Path.Combine(tempRoot, "Languages");
      Directory.CreateDirectory(languagesDir);
    }

    /// <inheritdoc/>
    public void Dispose() {
      if (Directory.Exists(tempRoot)) {
        Directory.Delete(tempRoot, recursive: true);
      }
    }

    [Fact]
    public void ResolveLanguageFilePath_ActiveExists_SelectsActiveFile() {
      string english = CreateKeyedFile(
        "English",
        "<LanguageData><Key1>English</Key1></LanguageData>"
      );
      string japanese = CreateKeyedFile(
        "Japanese",
        "<LanguageData><Key1>日本語</Key1></LanguageData>"
      );

      string? resolved =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          languagesDir,
          "Japanese"
        );

      Assert.Equal(japanese, resolved);
      Assert.NotEqual(english, resolved);
    }

    [Theory]
    [InlineData("French")]
    [InlineData("German")]
    [InlineData("ChineseSimplified")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../Outside")]
    [InlineData("Sub/Dir")]
    public void ResolveLanguageFilePath_MissingActive_DefaultsToEnglish(
      string? activeLanguage
    ) {
      string english = CreateKeyedFile(
        "English",
        "<LanguageData><Key1>English</Key1></LanguageData>"
      );
      CreateKeyedFile(
        "Japanese",
        "<LanguageData><Key1>日本語</Key1></LanguageData>"
      );

      string? resolved =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          languagesDir,
          activeLanguage
        );

      Assert.Equal(english, resolved);
    }

    [Fact]
    public void ResolveLanguageFilePath_LegacyExists_SelectsLegacyFile() {
      CreateKeyedFile(
        "English",
        "<LanguageData><Key1>English</Key1></LanguageData>"
      );
      string legacy = CreateKeyedFile(
        "SpanishLatin",
        "<LanguageData><Key1>Español</Key1></LanguageData>"
      );

      string? resolved =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          languagesDir,
          "Spanish (Latin America)",
          "SpanishLatin"
        );

      Assert.Equal(legacy, resolved);
    }

    [Fact]
    public void ResolveLanguageFilePath_NoEnglishFile_ReturnsNull() {
      CreateKeyedFile(
        "Japanese",
        "<LanguageData><Key1>日本語</Key1></LanguageData>"
      );

      string? resolved =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          languagesDir,
          "French"
        );

      Assert.Null(resolved);
    }

    [Fact]
    public void TryLoadKeyedFile_InvalidXml_ReturnsEmptySafely() {
      string badFile = CreateKeyedFile("English", "<LanguageData><Broken>");

      IReadOnlyDictionary<string, string> loaded =
        AutoCutBlightLocalizationLogic.TryLoadKeyedFile(badFile);

      Assert.Empty(loaded);
    }

    [Fact]
    public void ResolveTemplateAndFormat_HandlesFallbackAndArguments() {
      Dictionary<string, string> active = new() {
        { "OnlyActive", "Active {0}" }
      };
      Dictionary<string, string> english = new() {
        { "OnlyActive", "English {0}" },
        { "SharedKey", "Fallback {0}" }
      };

      string fromActive = AutoCutBlightLocalizationLogic.ResolveTemplate(
        "OnlyActive",
        active,
        english
      );
      string fromDefault = AutoCutBlightLocalizationLogic.ResolveTemplate(
        "SharedKey",
        active,
        english
      );
      string missing = AutoCutBlightLocalizationLogic.ResolveTemplate(
        "MissingKey",
        active,
        english
      );

      Assert.Equal("Active {0}", fromActive);
      Assert.Equal("Fallback {0}", fromDefault);
      Assert.Equal("MissingKey", missing);

      Assert.Equal(
        "Fallback 2500",
        AutoCutBlightLocalizationLogic.FormatText(fromDefault, 2500)
      );
      Assert.Equal(
        "Broken {0",
        AutoCutBlightLocalizationLogic.FormatText("Broken {0", 123)
      );
    }

    [Fact]
    public void Catalog_SelectsEnglishWhenGameLanguageFileNotFound() {
      CreateKeyedFile(
        "English",
        "<LanguageData>"
        + "<AutoCutBlight.SettingsTitle>"
        + "AutoCutBlight"
        + "</AutoCutBlight.SettingsTitle>"
        + "<AutoCutBlight.AutoCutMessage>"
        + "Auto-cut {0}."
        + "</AutoCutBlight.AutoCutMessage>"
        + "</LanguageData>"
      );
      CreateKeyedFile(
        "Japanese",
        "<LanguageData>"
        + "<AutoCutBlight.SettingsTitle>"
        + "AutoCutBlight"
        + "</AutoCutBlight.SettingsTitle>"
        + "</LanguageData>"
      );

      KeyedTranslationCatalog catalog = new();
      catalog.SetLanguagesRootDir(languagesDir);

      string missingLangMsg = catalog.Translate(
        AutoCutBlightLocalizationKeys.AutoCutMessage,
        "German",
        null,
        3
      );
      Assert.Equal("Auto-cut 3.", missingLangMsg);

      string partialLangFallback = catalog.Translate(
        AutoCutBlightLocalizationKeys.AutoCutMessage,
        "Japanese",
        null,
        5
      );
      Assert.Equal("Auto-cut 5.", partialLangFallback);
    }

    [Fact]
    public void Catalog_SetLanguagesRootDir_InvalidatesCacheOnChange() {
      CreateKeyedFile(
        "English",
        "<LanguageData><Key>First</Key></LanguageData>"
      );

      string altLanguagesDir = Path.Combine(tempRoot, "LanguagesAlt");
      string altEnglishDir = Path.Combine(
        altLanguagesDir,
        "English",
        AutoCutBlightLocalizationLogic.KeyedFolderName
      );
      Directory.CreateDirectory(altEnglishDir);
      File.WriteAllText(
        Path.Combine(
          altEnglishDir,
          AutoCutBlightLocalizationLogic.DefaultKeyedFileName
        ),
        "<LanguageData><Key>Second</Key></LanguageData>"
      );

      KeyedTranslationCatalog catalog = new();
      catalog.SetLanguagesRootDir(languagesDir);
      Assert.Equal("First", catalog.Translate("Key", "English"));

      catalog.SetLanguagesRootDir(altLanguagesDir);
      Assert.Equal("Second", catalog.Translate("Key", "English"));

      Assert.Equal(string.Empty, catalog.Translate(string.Empty, "English"));
    }

    [Fact]
    public async Task Catalog_ConcurrentAccess_RemainsThreadSafe() {
      CreateKeyedFile(
        "English",
        "<LanguageData><Key>EN {0}</Key></LanguageData>"
      );
      CreateKeyedFile(
        "Japanese",
        "<LanguageData><Key>JA {0}</Key></LanguageData>"
      );

      KeyedTranslationCatalog catalog = new();
      catalog.SetLanguagesRootDir(languagesDir);

      Task[] workers = Enumerable.Range(0, 8).Select(workerId =>
        Task.Run(() => {
          for (int i = 0; i < 200; i++) {
            if ((workerId + i) % 2 == 0) {
              Assert.Equal(
                $"JA {i}",
                catalog.Translate("Key", "Japanese", null, i)
              );
            } else {
              Assert.Equal(
                $"EN {i}",
                catalog.Translate("Key", "French", null, i)
              );
            }
          }
        })
      ).ToArray();

      await Task.WhenAll(workers);
    }

    [Fact]
    public async Task Catalog_ConcurrentRootDirSwitch_RemainsThreadSafe() {
      CreateKeyedFile(
        "English",
        "<LanguageData><Key>Value</Key></LanguageData>"
      );

      KeyedTranslationCatalog catalog = new();
      catalog.SetLanguagesRootDir(languagesDir);

      Task[] readers = Enumerable.Range(0, 6).Select(_ =>
        Task.Run(() => {
          for (int i = 0; i < 200; i++) {
            string result = catalog.Translate("Key", "English");
            Assert.True(result == "Value" || result == "Key");
          }
        })
      ).ToArray();

      Task writer = Task.Run(() => {
        for (int i = 0; i < 50; i++) {
          catalog.SetLanguagesRootDir(i % 2 == 0 ? null : languagesDir);
        }
      });

      await Task.WhenAll(readers.Append(writer));
    }

    [Fact]
    public void RepositoryLanguageFiles_AllParseWithConsistentKeys() {
      string? repoLanguagesDir =
        AutoCutBlightLocalizationLogic.ResolveLanguagesRootDir(
          null,
          typeof(AutoCutBlightLocalizationLogicTests).Assembly.Location
        );
      Assert.NotNull(repoLanguagesDir);

      string[] supportedLanguages = [
        "English",
        "Japanese",
        "ChineseTraditional",
        "Korean"
      ];

      string? englishPath =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          repoLanguagesDir,
          "English"
        );
      Assert.NotNull(englishPath);
      IReadOnlyDictionary<string, string> englishMap =
        AutoCutBlightLocalizationLogic.TryLoadKeyedFile(englishPath);
      Assert.NotEmpty(englishMap);

      foreach (string language in supportedLanguages) {
        string? filePath =
          AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
            repoLanguagesDir,
            language
          );
        Assert.NotNull(filePath);
        IReadOnlyDictionary<string, string> loaded =
          AutoCutBlightLocalizationLogic.TryLoadKeyedFile(filePath);
        Assert.Equal(
          englishMap.Keys.OrderBy(k => k),
          loaded.Keys.OrderBy(k => k)
        );
      }

      string? unsupportedFallback =
        AutoCutBlightLocalizationLogic.ResolveLanguageFilePath(
          repoLanguagesDir,
          "French"
        );
      Assert.Equal(englishPath, unsupportedFallback);
    }

    private string CreateKeyedFile(string languageFolder, string xmlContent) {
      string keyedDir = Path.Combine(
        languagesDir,
        languageFolder,
        AutoCutBlightLocalizationLogic.KeyedFolderName
      );
      Directory.CreateDirectory(keyedDir);
      string filePath = Path.Combine(
        keyedDir,
        AutoCutBlightLocalizationLogic.DefaultKeyedFileName
      );
      File.WriteAllText(filePath, xmlContent);
      return filePath;
    }
  }
}
