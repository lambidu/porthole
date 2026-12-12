namespace Porthole.Engine.Devices;

/// <summary>
/// A device named in the Admin and kept in <c>devices.xml</c>.
/// </summary>
/// <param name="Serial">
/// The serial adb knows it by.
/// </param>
/// <param name="Name">
/// The name the owner gave it.
/// </param>
/// <param name="Layout">
/// The layout it shows, or null for the active one.
/// </param>
public sealed record Device(String Serial, String Name, String? Layout);
