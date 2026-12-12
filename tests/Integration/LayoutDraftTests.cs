using Porthole.Admin;
using Porthole.Engine.Layouts;

namespace Porthole.Tests.Integration;

/// <summary>
/// The draft the Admin's page and its preview share: moves held until they are saved or thrown away.
/// </summary>
public sealed class LayoutDraftTests {

	/// <summary>
	/// A move gives one placement new cells, keeps the rest as they were, and tells both pages.
	/// </summary>
	[Fact]
	public void Move_GivesOnePlacementNewCells_AndReports() {
		var draft = new LayoutDraft();
		var reported = 0;
		draft.Changed += () => {
			reported++;
		};
		Placement[] placements = [LayoutDraftTests.At(0, 0), LayoutDraftTests.At(1, 0)];

		draft.Move(placements, 1, 2, 3, 4, 5);

		var moved = draft.Placements!;
		Assert.Same(placements[0], moved[0]);
		Assert.Equal((2, 3, 4, 5), (moved[1].X, moved[1].Y, moved[1].W, moved[1].H));
		Assert.Equal("number", moved[1].Widget);
		Assert.Equal(1, reported);
	}

	/// <summary>
	/// A move onto cells another placement covers is refused, so no widget ends up hidden under another.
	/// </summary>
	[Fact]
	public void Move_OntoAnotherPlacement_IsRefused() {
		var draft = new LayoutDraft();
		var reported = 0;
		draft.Changed += () => {
			reported++;
		};

		draft.Move([LayoutDraftTests.At(0, 0), LayoutDraftTests.At(2, 0)], 0, 1, 0, 2, 1);

		Assert.Null(draft.Placements);
		Assert.Equal(0, reported);
	}

	/// <summary>
	/// A widget dropped on free cells waits there, as large as the room allows up to 6 by 3, until it is given an
	/// output; then it is added after the others.
	/// </summary>
	[Fact]
	public void Drop_ThenBind_AddsThePlacement() {
		var draft = new LayoutDraft();
		Placement[] placements = [LayoutDraftTests.At(4, 0)];

		Assert.True(draft.Drop(placements, 10, 10, "gauge", 1, 0));
		Assert.Equal(("gauge", 1, 0, 3, 3), (draft.Dropped!.Widget, draft.Dropped.X, draft.Dropped.Y, draft.Dropped.W, draft.Dropped.H));
		draft.Bind(placements, "gpu", "temp");

		var added = draft.Placements![1];
		Assert.Equal(("gauge", "gpu", "temp", 1, 0, 3, 3), (added.Widget, added.Provider, added.Output, added.X, added.Y, added.W, added.H));
		Assert.Null(draft.Dropped);
	}

	/// <summary>
	/// A widget dropped on a placement's cells is refused.
	/// </summary>
	[Fact]
	public void Drop_OntoAPlacement_IsRefused() {
		var draft = new LayoutDraft();

		Assert.False(draft.Drop([LayoutDraftTests.At(0, 0)], 10, 10, "gauge", 0, 0));
		Assert.Null(draft.Dropped);
	}

	/// <summary>
	/// Cancelling forgets the dropped widget and keeps the moves.
	/// </summary>
	[Fact]
	public void Cancel_ForgetsTheDrop_AndKeepsTheMoves() {
		var draft = new LayoutDraft();
		Placement[] placements = [LayoutDraftTests.At(0, 0)];
		draft.Move(placements, 0, 0, 1, 1, 1);
		draft.Drop(draft.Placements!, 10, 10, "gauge", 5, 5);

		draft.Cancel();

		Assert.Null(draft.Dropped);
		Assert.Equal(1, draft.Placements![0].Y);
	}

	/// <summary>
	/// Clearing forgets the moves, so the pages draw the saved layout again.
	/// </summary>
	[Fact]
	public void Clear_ForgetsTheMoves_AndReports() {
		var draft = new LayoutDraft();
		draft.Move([LayoutDraftTests.At(0, 0)], 0, 1, 1, 1, 1);
		var reported = 0;
		draft.Changed += () => {
			reported++;
		};

		draft.Clear();

		Assert.Null(draft.Placements);
		Assert.Equal(1, reported);
	}

	private static Placement At(Int32 x, Int32 y) {
		return new Placement { Widget = "number", Provider = "cpu", Output = "total", X = x, Y = y, W = 1, H = 1, Settings = new Dictionary<String, String>() };
	}
}
