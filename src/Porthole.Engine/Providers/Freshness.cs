namespace Porthole.Engine.Providers;

/// <summary>
/// Whether an output's value can be trusted right now.
/// </summary>
public enum Freshness {

	/// <summary>
	/// No value yet.
	/// </summary>
	Waiting,

	/// <summary>
	/// The last fetch gave this value.
	/// </summary>
	Fresh,

	/// <summary>
	/// The last fetch failed; the value, if any, is the last one known.
	/// </summary>
	Stale,
}
