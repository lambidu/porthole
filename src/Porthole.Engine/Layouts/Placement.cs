namespace Porthole.Engine.Layouts;

/// <summary>
/// A widget placed on a layout: its cells, the output it shows and its settings.
/// </summary>
public sealed class Placement {

	/// <summary>
	/// The widget's name.
	/// </summary>
	public required String Widget { get; init; }

	/// <summary>
	/// The provider whose output it shows.
	/// </summary>
	public required String Provider { get; init; }

	/// <summary>
	/// The output it shows.
	/// </summary>
	public required String Output { get; init; }

	/// <summary>
	/// The first column, counted from 0.
	/// </summary>
	public required Int32 X { get; init; }

	/// <summary>
	/// The first row, counted from 0.
	/// </summary>
	public required Int32 Y { get; init; }

	/// <summary>
	/// The width, in cells.
	/// </summary>
	public required Int32 W { get; init; }

	/// <summary>
	/// The height, in cells.
	/// </summary>
	public required Int32 H { get; init; }

	/// <summary>
	/// The values of the widget's params, by name.
	/// </summary>
	public required IReadOnlyDictionary<String, String> Settings { get; init; }
}
