namespace Porthole.Engine.Widgets;

/// <summary>
/// The type of a param, which decides how the Admin edits it.
/// </summary>
public enum ParamType {

	/// <summary>
	/// Free text.
	/// </summary>
	Text,

	/// <summary>
	/// A number.
	/// </summary>
	Number,

	/// <summary>
	/// On or off.
	/// </summary>
	Bool,

	/// <summary>
	/// One of a list of options.
	/// </summary>
	Choice,

	/// <summary>
	/// A colour.
	/// </summary>
	Color,

	/// <summary>
	/// An action the placement chooses, such as <c>docker.restart(container: row.id)</c>.
	/// </summary>
	Action,
}
