using Porthole.Engine.Layouts;

namespace Porthole.Admin;

/// <summary>
/// The moves made in the Admin and not yet saved. The page with the Save button and the preview it frames run in
/// separate documents, and meet here.
/// </summary>
public sealed class LayoutDraft {
	private List<Placement>? placements;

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

		var covered = placements.Where((other, position) => {
			return position != index && x < other.X + other.W && other.X < x + w && y < other.Y + other.H && other.Y < y + h;
		});
		if (covered.Any()) {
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
	/// Forgets the moves, once they are saved or thrown away.
	/// </summary>
	public void Clear() {
		this.placements = null;
		this.Changed?.Invoke();
	}
}
