namespace Porthole.Engine.Themes;

/// <summary>
/// A compiled theme.
/// </summary>
/// <param name="Css">
/// The CSS the device receives.
/// </param>
/// <param name="Version">
/// A short hash of the CSS, put in its URL so a changed theme is fetched again.
/// </param>
public sealed record Theme(String Css, String Version);
