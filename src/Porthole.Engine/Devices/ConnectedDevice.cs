namespace Porthole.Engine.Devices;

/// <summary>
/// A device adb can see right now.
/// </summary>
/// <param name="Serial">
/// The serial adb knows it by.
/// </param>
/// <param name="State">
/// What adb says of it: <c>device</c> when it is ready, <c>unauthorized</c> until USB debugging is allowed on it.
/// </param>
/// <param name="Model">
/// Its model as the device reports it, or an empty string when adb cannot ask it yet.
/// </param>
public sealed record ConnectedDevice(String Serial, String State, String Model);
