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
