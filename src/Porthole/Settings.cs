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

	/// <summary>
	/// The folder holding <c>providers/</c>, <c>widgets/</c>, <c>layouts/</c> and <c>themes/</c>; next to the
	/// executable by default.
	/// </summary>
	public String DataFolder { get; set; } = Path.Combine(AppContext.BaseDirectory, "data");

	/// <summary>
	/// Folders added to the server's own <c>PATH</c> when it looks for commands such as <c>adb</c> and
	/// <c>nvidia-smi</c>. A service does not inherit a desktop session's <c>PATH</c>, so its tools are listed here.
	/// </summary>
	public String[] Tools { get; set; } = [];

	/// <summary>
	/// The layout the Display shows.
	/// </summary>
	public String Layout { get; set; } = "main";
}
