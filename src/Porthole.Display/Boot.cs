namespace Porthole.Display;

/// <summary>
/// Identifies this run of the server. A page keeps the ID it was drawn with and asks for it again; a different answer
/// means the server has restarted and the page must load afresh.
/// </summary>
public static class Boot {
	/// <summary>
	/// The ID of this run, fixed when the process starts.
	/// </summary>
	public static String ID { get; } = Guid.NewGuid().ToString("N");
}
