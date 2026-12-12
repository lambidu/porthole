namespace Porthole.Engine.Providers;

/// <summary>
/// The form an output's value takes and a widget accepts.
/// </summary>
public enum Shape {

	/// <summary>
	/// A value, a unit, an optional maximum, and its recent history.
	/// </summary>
	Metric,

	/// <summary>
	/// A list of entries, each with a title, time, link, severity and detail.
	/// </summary>
	Items,

	/// <summary>
	/// Rows with named columns.
	/// </summary>
	Table,

	/// <summary>
	/// One state, ok, warning or failing, with a label.
	/// </summary>
	Status,
}
