namespace Porthole.Display;

/// <summary>
/// What the Display shows.
/// </summary>
public sealed class DisplayOptions {

	/// <summary>
	/// The name of the layout shown at the Display's root.
	/// </summary>
	public String Layout { get; init; } = "main";

	/// <summary>
	/// The PC's port the Display listens on, which adb forwards each device's port 5090 to.
	/// </summary>
	public Int32 Port { get; init; } = 5090;
}
