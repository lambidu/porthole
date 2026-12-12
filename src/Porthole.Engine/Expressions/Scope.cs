namespace Porthole.Engine.Expressions;

/// <summary>
/// What an expression can read: named values, the PC's current time, and the samples its <c>rate</c> calls keep
/// between evaluations.
/// </summary>
public sealed class Scope {

	/// <summary>
	/// The named values an expression's paths start from, such as <c>value</c>, <c>row</c> or <c>settings</c>.
	/// </summary>
	public Dictionary<String, Object?> Values { get; } = [];

	/// <summary>
	/// The time the expression is evaluated at, taken from the PC.
	/// </summary>
	public DateTimeOffset Now { get; set; } = DateTimeOffset.Now;

	/// <summary>
	/// The previous samples of <c>rate</c> calls. A runner keeps one for as long as it runs.
	/// </summary>
	public Samples Samples { get; set; } = new Samples();
}
