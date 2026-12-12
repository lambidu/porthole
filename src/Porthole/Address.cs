namespace Porthole;

/// <summary>
/// Where one of the server's UIs listens: a host, a port and a base path.
/// </summary>
public sealed class Address {

	/// <summary>
	/// The host to bind to. Anything other than <c>127.0.0.1</c> makes the UI reachable from the network.
	/// </summary>
	public String Host { get; set; } = "127.0.0.1";

	/// <summary>
	/// The port to bind to; <c>0</c> picks a free one.
	/// </summary>
	public Int32 Port { get; set; }

	/// <summary>
	/// The path the UI is served under.
	/// </summary>
	public String Path { get; set; } = "/";
}
