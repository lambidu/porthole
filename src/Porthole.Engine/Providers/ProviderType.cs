namespace Porthole.Engine.Providers;

/// <summary>
/// How an implementation fetches its raw data.
/// </summary>
public enum ProviderType {

	/// <summary>
	/// Reads a file.
	/// </summary>
	File,

	/// <summary>
	/// Runs a program with an argument list and reads what it prints.
	/// </summary>
	Command,

	/// <summary>
	/// Sends a request over TCP or a Unix socket and reads the response.
	/// </summary>
	Http,
}
