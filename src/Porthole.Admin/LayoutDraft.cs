using Porthole.Engine.Layouts;

namespace Porthole.Admin;

/// <summary>
/// The moves made in the Admin and not yet saved. The page with the Save button and the preview it frames run in
/// separate documents, and meet here.
/// </summary>
public sealed class LayoutDraft {
	private List<Placement>? placements;
	private DroppedWidget? dropped;

	/// <summary>
	/// Raised after a placement is moved, or the moves are saved or discarded.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// The placements with their unsaved moves, or null when there are none.
	/// </summary>
	public IReadOnlyList<Placement>? Placements {
		get {
			return this.placements;
		}
	}

	/// <summary>
	/// The widget dropped from the gallery and waiting for an output, or null.
	/// </summary>
	public DroppedWidget? Dropped {
		get {
			return this.dropped;
		}
	}

	/// <summary>
	/// Gives a placement new cells, unless another placement covers any of them.
	/// </summary>
	/// <param name="placements">
	/// The placements as they are drawn now, saved or not.
	/// </param>
	/// <param name="index">
	/// The placement's position in the layout.
	/// </param>
	/// <param name="x">
	/// The first column, counted from 0.
	/// </param>
	/// <param name="y">
	/// The first row, counted from 0.
	/// </param>
	/// <param name="w">
	/// The width, in cells.
	/// </param>
	/// <param name="h">
	/// The height, in cells.
	/// </param>
	public void Move(IReadOnlyList<Placement> placements, Int32 index, Int32 x, Int32 y, Int32 w, Int32 h) {
		ArgumentNullException.ThrowIfNull(placements);

		if (LayoutDraft.Covers(placements, index, x, y, w, h)) {
			return;
		}
		var moved = placements.ToList();
		var placement = moved[index];
		moved[index] = new Placement {
			Widget = placement.Widget,
			Provider = placement.Provider,
			Output = placement.Output,
			X = x,
			Y = y,
			W = w,
			H = h,
			Settings = placement.Settings,
		};
		this.placements = moved;
		this.Changed?.Invoke();
	}

	/// <summary>
	/// Holds a widget dropped from the gallery on free cells until it is given an output. It takes as much room as is
	/// free there, up to 6 columns by 3 rows.
	/// </summary>
	/// <param name="placements">
	/// The placements as they are drawn now, saved or not.
	/// </param>
	/// <param name="columns">
	/// How many columns the grid has.
	/// </param>
	/// <param name="rows">
	/// How many rows the grid has.
	/// </param>
	/// <param name="widget">
	/// The widget's name.
	/// </param>
	/// <param name="x">
	/// The column it was dropped on, counted from 0.
	/// </param>
	/// <param name="y">
	/// The row it was dropped on, counted from 0.
	/// </param>
	/// <returns>
	/// False when a placement already covers the cell it was dropped on.
	/// </returns>
	public Boolean Drop(IReadOnlyList<Placement> placements, Int32 columns, Int32 rows, String widget, Int32 x, Int32 y) {
		ArgumentNullException.ThrowIfNull(placements);
		ArgumentNullException.ThrowIfNull(widget);

		var sizes = Enumerable.Range(1, 6).SelectMany((w) => {
			return Enumerable.Range(1, 3).Select((h) => {
				return (W: w, H: h);
			});
		}).OrderByDescending((size) => {
			return size.W * size.H;
		}).ThenByDescending((size) => {
			return size.W;
		});
		foreach (var (w, h) in sizes) {
			if (x + w <= columns && y + h <= rows && !LayoutDraft.Covers(placements, -1, x, y, w, h)) {
				this.dropped = new DroppedWidget(widget, x, y, w, h);
				this.Changed?.Invoke();
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Adds the dropped widget as a placement showing an output.
	/// </summary>
	/// <param name="placements">
	/// The placements as they are drawn now, saved or not.
	/// </param>
	/// <param name="provider">
	/// The provider whose output it shows.
	/// </param>
	/// <param name="output">
	/// The output it shows.
	/// </param>
	public void Bind(IReadOnlyList<Placement> placements, String provider, String output) {
		ArgumentNullException.ThrowIfNull(placements);
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentNullException.ThrowIfNull(output);

		if (this.dropped is not DroppedWidget drop) {
			return;
		}
		this.placements = [.. placements, new Placement {
			Widget = drop.Widget,
			Provider = provider,
			Output = output,
			X = drop.X,
			Y = drop.Y,
			W = drop.W,
			H = drop.H,
			Settings = new Dictionary<String, String>(),
		}];
		this.dropped = null;
		this.Changed?.Invoke();
	}

	/// <summary>
	/// Forgets the dropped widget, and keeps the moves.
	/// </summary>
	public void Cancel() {
		this.dropped = null;
		this.Changed?.Invoke();
	}

	/// <summary>
	/// Forgets the moves and any dropped widget, once they are saved or thrown away.
	/// </summary>
	public void Clear() {
		this.placements = null;
		this.dropped = null;
		this.Changed?.Invoke();
	}

	private static Boolean Covers(IReadOnlyList<Placement> placements, Int32 index, Int32 x, Int32 y, Int32 w, Int32 h) {
		return placements.Where((other, position) => {
			return position != index && x < other.X + other.W && other.X < x + w && y < other.Y + other.H && other.Y < y + h;
		}).Any();
	}

	/// <summary>
	/// A widget dropped from the gallery, on the cells it will take once it is given an output.
	/// </summary>
	/// <param name="Widget">
	/// The widget's name.
	/// </param>
	/// <param name="X">
	/// The first column, counted from 0.
	/// </param>
	/// <param name="Y">
	/// The first row, counted from 0.
	/// </param>
	/// <param name="W">
	/// The width, in cells.
	/// </param>
	/// <param name="H">
	/// The height, in cells.
	/// </param>
	public sealed record DroppedWidget(String Widget, Int32 X, Int32 Y, Int32 W, Int32 H);
}
