using Porthole.Engine.Definitions;

namespace Porthole.Engine.Layouts;

/// <summary>
/// A grid and the widgets placed on it.
/// </summary>
public sealed class Layout {

	/// <summary>
	/// The layout's name.
	/// </summary>
	public String Name { get; private init; } = String.Empty;

	/// <summary>
	/// How many columns the grid has.
	/// </summary>
	public Int32 Columns { get; private init; }

	/// <summary>
	/// How many rows the grid has.
	/// </summary>
	public Int32 Rows { get; private init; }

	/// <summary>
	/// The theme it is drawn with, or null for the default one.
	/// </summary>
	public String? Theme { get; private init; }

	/// <summary>
	/// The least time between two renders of one placement.
	/// </summary>
	public TimeSpan Refresh { get; private init; }

	/// <summary>
	/// The widgets placed on it.
	/// </summary>
	public IReadOnlyList<Placement> Placements { get; private init; } = [];

	/// <summary>
	/// Reads a layout definition.
	/// </summary>
	/// <param name="xml">
	/// The file's content.
	/// </param>
	/// <param name="file">
	/// The file's name, for errors.
	/// </param>
	/// <returns>
	/// The layout.
	/// </returns>
	/// <exception cref="DefinitionException">
	/// The file is malformed, or a placement does not fit the grid.
	/// </exception>
	public static Layout Parse(String xml, String file) {
		ArgumentNullException.ThrowIfNull(xml);
		ArgumentNullException.ThrowIfNull(file);

		var reader = new Reader(file);
		var root = reader.Root(xml, "Layout");
		var columns = reader.Integer(root, "columns");
		var rows = reader.Integer(root, "rows");
		if (columns < 1 || rows < 1) {
			throw reader.Error(root, "A layout needs at least one column and one row.");
		}

		return new Layout {
			Name = reader.Required(root, "name"),
			Columns = columns,
			Rows = rows,
			Theme = reader.Optional(root, "theme"),
			Refresh = reader.Duration(root, "refresh", TimeSpan.FromSeconds(2)),
			Placements = [.. root.Elements("Placement").Select((element) => {
				var output = reader.Required(element, "output");
				var dot = output.IndexOf('.');
				if (dot <= 0 || dot == output.Length - 1) {
					throw reader.Error(element, $"output '{output}' is not named provider.output.");
				}
				var placement = new Placement {
					Widget = reader.Required(element, "widget"),
					Provider = output[..dot],
					Output = output[(dot + 1)..],
					X = reader.Integer(element, "x"),
					Y = reader.Integer(element, "y"),
					W = reader.Integer(element, "w"),
					H = reader.Integer(element, "h"),
					Settings = element.Elements("Setting").ToDictionary((setting) => {
						return reader.Required(setting, "name");
					}, (setting) => {
						return setting.Value;
					}),
				};
				if (placement.X < 0 || placement.Y < 0 || placement.W < 1 || placement.H < 1 || placement.X + placement.W > columns || placement.Y + placement.H > rows) {
					throw reader.Error(element, $"The placement at {placement.X},{placement.Y} sized {placement.W}x{placement.H} does not fit a {columns}x{rows} grid.");
				}
				return placement;
			})],
		};
	}
}
