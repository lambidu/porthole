namespace Porthole.Engine.Providers;

/// <summary>
/// One way of fulfilling a provider's contract, for one OS or one piece of hardware.
/// </summary>
public sealed class Implementation {

	/// <summary>
	/// The OSes it runs on: <c>linux</c>, <c>windows</c>, <c>macos</c>. Empty means any.
	/// </summary>
	public required String[] Os { get; init; }

	/// <summary>
	/// The tools it needs on the server's tool path.
	/// </summary>
	public required String[] Requires { get; init; }

	/// <summary>
	/// How it fetches.
	/// </summary>
	public required ProviderType Type { get; init; }

	/// <summary>
	/// How often it fetches.
	/// </summary>
	public required TimeSpan Interval { get; init; }

	/// <summary>
	/// How long a command may run before it is stopped.
	/// </summary>
	public required TimeSpan Timeout { get; init; }

	/// <summary>
	/// The file a <see cref="ProviderType.File" /> implementation reads.
	/// </summary>
	public String Path { get; init; } = String.Empty;

	/// <summary>
	/// The Unix socket a <see cref="ProviderType.Http" /> implementation sends its requests over.
	/// </summary>
	public String Socket { get; init; } = String.Empty;

	/// <summary>
	/// The program a <see cref="ProviderType.Command" /> implementation runs.
	/// </summary>
	public String Program { get; init; } = String.Empty;

	/// <summary>
	/// The program's arguments, each passed as one value and never split or given to a shell.
	/// </summary>
	public String[] Arguments { get; init; } = [];

	/// <summary>
	/// How it runs each action.
	/// </summary>
	public RunRule[] Runs { get; init; } = [];

	/// <summary>
	/// How it fills each output.
	/// </summary>
	public required Fill[] Fills { get; init; }
}
