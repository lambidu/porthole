namespace Porthole;

/// <summary>
/// The server's settings, read from the <c>Porthole</c> section of its configuration.
/// </summary>
public sealed class Settings {

	/// <summary>
	/// Where the Display listens. Its port is the one <c>adb reverse</c> forwards to the device.
	/// </summary>
	public Address Display { get; set; } = new Address { Port = 5090 };

	/// <summary>
	/// Where the Admin listens. Its port is never forwarded.
	/// </summary>
	public Address Admin { get; set; } = new Address { Port = 5091 };
}
