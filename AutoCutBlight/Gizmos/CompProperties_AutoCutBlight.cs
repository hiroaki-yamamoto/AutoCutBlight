using Verse;

namespace AutoCutBlight {
  /// <summary>
  /// Component properties attaching <see cref="CompAutoCutBlight"/> to
  /// plant-growing buildings.
  /// </summary>
  public sealed class CompProperties_AutoCutBlight : CompProperties {
    /// <summary>
    /// Initializes a new instance targeting
    /// <see cref="CompAutoCutBlight"/>.
    /// </summary>
    public CompProperties_AutoCutBlight() {
      compClass = typeof(CompAutoCutBlight);
    }
  }
}
