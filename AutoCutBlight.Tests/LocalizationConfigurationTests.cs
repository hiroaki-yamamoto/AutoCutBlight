using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace AutoCutBlight.Tests {
  /// <summary>
  /// Verifies mod folder loading configuration and keyed language files.
  /// </summary>
  public sealed class LocalizationConfigurationTests {
    private static readonly string[] ExpectedLanguages = {
      "English",
      "Japanese",
      "ChineseTraditional",
      "Korean"
    };

    private static readonly string[] ExpectedKeys = {
      "AutoCutBlight.SettingsTitle",
      "AutoCutBlight.CutDelayLabel",
      "AutoCutBlight.CutDelayTooltip",
      "AutoCutBlight.TicksPerHourInfo",
      "AutoCutBlight.CutDelayRangeNote",
      "AutoCutBlight.NotifyOnAutoCutLabel",
      "AutoCutBlight.NotifyOnAutoCutTooltip",
      "AutoCutBlight.AutoCutMessage",
      "AutoCutBlight.GizmoLabel",
      "AutoCutBlight.GizmoDesc"
    };

    [Fact]
    public void LoadFolders_IncludesRootAndVersion17() {
      string repoRoot = FindRepoRoot();
      string loadFoldersPath = Path.Combine(repoRoot, "LoadFolders.xml");
      Assert.True(
        File.Exists(loadFoldersPath),
        "LoadFolders.xml must exist so RimWorld loads root Languages/."
      );

      XDocument doc = XDocument.Load(loadFoldersPath);
      XElement? root = doc.Root;
      Assert.NotNull(root);
      Assert.Equal("loadFolders", root!.Name.LocalName);

      XElement? v17 = root.Element("v1.7");
      Assert.NotNull(v17);

      List<string> folders = v17!
        .Elements("li")
        .Select(el => el.Value.Trim())
        .ToList();

      int rootIndex = folders.IndexOf("/");
      int versionIndex = folders.IndexOf("1.7");
      Assert.True(rootIndex >= 0, "v1.7 must include root folder '/'.");
      Assert.True(versionIndex >= 0, "v1.7 must include '1.7' folder.");
      Assert.True(
        rootIndex < versionIndex,
        "Root folder '/' should load before version folder '1.7'."
      );
    }

    [Fact]
    public void KeyedLanguageFiles_ExistAndDefineAllExpectedKeys() {
      string repoRoot = FindRepoRoot();
      HashSet<string> expected = new(ExpectedKeys, StringComparer.Ordinal);

      foreach (string language in ExpectedLanguages) {
        string xmlPath = Path.Combine(
          repoRoot,
          "Languages",
          language,
          "Keyed",
          "AutoCutBlight.xml"
        );
        Assert.True(
          File.Exists(xmlPath),
          $"Missing keyed language file: {xmlPath}"
        );

        XDocument doc = XDocument.Load(xmlPath);
        XElement? root = doc.Root;
        Assert.NotNull(root);
        Assert.Equal("LanguageData", root!.Name.LocalName);

        List<XElement> entries = root.Elements().ToList();
        HashSet<string> actual = new(StringComparer.Ordinal);
        foreach (XElement entry in entries) {
          string key = entry.Name.LocalName;
          Assert.True(
            actual.Add(key),
            $"Duplicate key '{key}' in {language}."
          );
          Assert.False(
            string.IsNullOrWhiteSpace(entry.Value),
            $"Empty value for key '{key}' in {language}."
          );
        }

        Assert.Equal(expected, actual);
      }
    }

    private static string FindRepoRoot() {
      DirectoryInfo? dir = new(AppContext.BaseDirectory);
      while (dir != null) {
        string marker = Path.Combine(dir.FullName, "AutoCutBlight.slnx");
        if (File.Exists(marker)) {
          return dir.FullName;
        }
        dir = dir.Parent;
      }
      throw new DirectoryNotFoundException(
        "Could not locate repository root containing AutoCutBlight.slnx."
      );
    }
  }
}
