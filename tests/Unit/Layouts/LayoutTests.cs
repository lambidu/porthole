using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;

namespace Porthole.Tests.Unit.Layouts;

/// <summary>
/// Reading a layout: its grid and its placements, and what is wrong with one that cannot be drawn.
/// </summary>
public sealed class LayoutTests {

	/// <summary>
	/// The grid, theme, refresh and every placement with its cells, output and settings are read.
	/// </summary>
	[Fact]
	public void Parse_ReadsGridAndPlacements() {
		var layout = Layout.Parse("""
			<Layout name="main" columns="24" rows="18" theme="dark" refresh="1s">
				<Placement widget="number" output="cpu.total" x="0" y="1" w="6" h="5">
					<Setting name="title">CPU</Setting>
				</Placement>
			</Layout>
			""", "main.xml");

		Assert.Equal("main", layout.Name);
		Assert.Equal(24, layout.Columns);
		Assert.Equal(18, layout.Rows);
		Assert.Equal("dark", layout.Theme);
		Assert.Equal(TimeSpan.FromSeconds(1), layout.Refresh);
		var placement = Assert.Single(layout.Placements);
		Assert.Equal("number", placement.Widget);
		Assert.Equal("cpu", placement.Provider);
		Assert.Equal("total", placement.Output);
		Assert.Equal((0, 1, 6, 5), (placement.X, placement.Y, placement.W, placement.H));
		Assert.Equal("CPU", placement.Settings["title"]);
	}

	/// <summary>
	/// A layout's placements re-render at most every 2 s unless it says otherwise.
	/// </summary>
	[Fact]
	public void Parse_NoRefresh_DefaultsToTwoSeconds() {
		var layout = Layout.Parse("""<Layout name="main" columns="4" rows="4" />""", "main.xml");

		Assert.Equal(TimeSpan.FromSeconds(2), layout.Refresh);
	}

	/// <summary>
	/// A placement that does not fit the grid fails on its line.
	/// </summary>
	[Theory]
	[InlineData("x=\"20\" y=\"0\" w=\"6\" h=\"1\"")]
	[InlineData("x=\"0\" y=\"-1\" w=\"1\" h=\"1\"")]
	[InlineData("x=\"0\" y=\"0\" w=\"0\" h=\"1\"")]
	public void Parse_PlacementOutsideGrid_Fails(String cells) {
		var error = Assert.Throws<DefinitionException>(() => {
			Layout.Parse($"""
				<Layout name="main" columns="24" rows="18">
					<Placement widget="number" output="cpu.total" {cells} />
				</Layout>
				""", "main.xml");
		});

		Assert.Equal(2, error.Line);
	}

	/// <summary>
	/// An output is named <c>provider.output</c>.
	/// </summary>
	[Fact]
	public void Parse_OutputWithoutProvider_Fails() {
		Assert.Throws<DefinitionException>(() => {
			Layout.Parse("""<Layout name="main" columns="4" rows="4"><Placement widget="n" output="total" x="0" y="0" w="1" h="1" /></Layout>""", "main.xml");
		});
	}
}
