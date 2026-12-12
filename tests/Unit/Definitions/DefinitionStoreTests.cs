using Blazorify.Bootstrap;
using Porthole.Engine.Definitions;
using Placement = Porthole.Engine.Layouts.Placement;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Definitions;

/// <summary>
/// The definition store: loading every file in the data folder, reporting the broken ones, and following edits on
/// disk without a restart.
/// </summary>
public sealed class DefinitionStoreTests : IDisposable {
	private static readonly KitRegistry Kit = new KitRegistry([typeof(BuiCard).Assembly]);

	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Valid files load; a broken one is reported with its file and skipped, and the rest still load.
	/// </summary>
	[Fact]
	public void Load_BrokenFile_IsReportedAndSkipped() {
		this.WriteProvider("cpu.xml", "cpu");
		this.Write("providers/broken.xml", "<Provider name=\"broken\"><Output shape=\"Metric\" /></Provider>");

		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();

			Assert.True(store.Providers.ContainsKey("cpu"));
			Assert.False(store.Providers.ContainsKey("broken"));
			var error = Assert.Single(store.Errors);
			Assert.EndsWith("broken.xml", error.File);
		}
	}

	/// <summary>
	/// Widgets and layouts load from their own folders, a widget checked against the kit.
	/// </summary>
	[Fact]
	public void Load_ReadsWidgetsAndLayouts() {
		this.Write("widgets/number.xml", "<Widget name=\"number\" accepts=\"Metric\"><BuiText>{value}</BuiText></Widget>");
		this.Write("widgets/broken.xml", "<Widget name=\"broken\" accepts=\"Metric\"><BuiNope /></Widget>");
		this.Write("layouts/main.xml", "<Layout name=\"main\" columns=\"4\" rows=\"4\" />");

		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();

			Assert.Equal(["number"], store.Widgets.Keys);
			Assert.Equal(["main"], store.Layouts.Keys);
			Assert.EndsWith("broken.xml", Assert.Single(store.Errors).File);
		}
	}

	/// <summary>
	/// A layout saved while the server runs is loaded, so the Display follows it.
	/// </summary>
	[Fact]
	public async Task Watch_NewLayout_IsLoaded() {
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var changed = DefinitionStoreTests.NextChange(store);
			store.Watch();

			this.Write("layouts/main.xml", "<Layout name=\"main\" columns=\"4\" rows=\"4\" />");

			await changed.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.True(store.Layouts.ContainsKey("main"));
		}
	}

	/// <summary>
	/// A file added while the server runs is loaded, and listeners are told, so a new provider appears in the
	/// Admin without a restart.
	/// </summary>
	[Fact]
	public async Task Watch_NewFile_IsLoaded() {
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var changed = DefinitionStoreTests.NextChange(store);
			store.Watch();

			this.WriteProvider("gpu.xml", "gpu");

			await changed.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.True(store.Providers.ContainsKey("gpu"));
		}
	}

	/// <summary>
	/// An edit that breaks a file keeps the last good version in use and reports the error, so a typo while
	/// editing does not blank the Display.
	/// </summary>
	[Fact]
	public async Task Watch_BrokenEdit_KeepsLastGood() {
		this.WriteProvider("cpu.xml", "cpu");
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var loaded = store.Providers["cpu"];
			var changed = DefinitionStoreTests.NextChange(store);
			store.Watch();

			this.Write("providers/cpu.xml", "<Provider name=\"cpu\"><Output shape=\"Metric\" /></Provider>");

			await changed.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.Same(loaded, store.Providers["cpu"]);
			Assert.EndsWith("cpu.xml", Assert.Single(store.Errors).File);
		}
	}

	/// <summary>
	/// A deleted file's definition is gone.
	/// </summary>
	[Fact]
	public async Task Watch_DeletedFile_IsRemoved() {
		this.WriteProvider("cpu.xml", "cpu");
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var changed = DefinitionStoreTests.NextChange(store);
			store.Watch();

			File.Delete(Path.Combine(this.folder, "providers", "cpu.xml"));

			await changed.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.False(store.Providers.ContainsKey("cpu"));
		}
	}

	/// <summary>
	/// Arranging a layout writes each placement's new cells into its file and loads it, and leaves everything else in
	/// the file as it was written by hand.
	/// </summary>
	[Fact]
	public void Arrange_MovedPlacement_IsWrittenAndLoaded() {
		this.Write("layouts/main.xml", """
			<Layout name="main" columns="4" rows="4">
				<!-- kept -->
				<Placement widget="number" output="cpu.value" x="0" y="0" w="1" h="1">
					<Setting name="title">CPU</Setting>
				</Placement>
			</Layout>
			""");
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var placement = store.Layouts["main"].Placements[0];

			store.Arrange("main", [new Placement { Widget = placement.Widget, Provider = placement.Provider, Output = placement.Output, X = 2, Y = 1, W = 2, H = 3, Settings = placement.Settings }]);

			var moved = store.Layouts["main"].Placements[0];
			Assert.Equal((2, 1, 2, 3), (moved.X, moved.Y, moved.W, moved.H));
			var file = File.ReadAllText(Path.Combine(this.folder, "layouts", "main.xml"));
			Assert.Contains("<!-- kept -->", file);
			Assert.Contains("<Setting name=\"title\">CPU</Setting>", file);
			Assert.Contains("x=\"2\" y=\"1\" w=\"2\" h=\"3\"", file);
		}
	}

	/// <summary>
	/// A placement added after the file's own is written as a new element, with its widget, output, cells and
	/// settings.
	/// </summary>
	[Fact]
	public void Arrange_AddedPlacement_IsWrittenAndLoaded() {
		this.Write("layouts/main.xml", """<Layout name="main" columns="4" rows="4"><Placement widget="number" output="cpu.value" x="0" y="0" w="1" h="1" /></Layout>""");
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var kept = store.Layouts["main"].Placements[0];

			store.Arrange("main", [kept, new Placement { Widget = "gauge", Provider = "gpu", Output = "temp", X = 1, Y = 2, W = 3, H = 2, Settings = new Dictionary<String, String> { ["title"] = "GPU" } }]);

			var added = store.Layouts["main"].Placements[1];
			Assert.Equal(("gauge", "gpu", "temp"), (added.Widget, added.Provider, added.Output));
			Assert.Equal((1, 2, 3, 2), (added.X, added.Y, added.W, added.H));
			Assert.Equal("GPU", added.Settings["title"]);
		}
	}

	/// <summary>
	/// A placement arranged off the grid is refused, and the file stays as it was.
	/// </summary>
	[Fact]
	public void Arrange_OffTheGrid_IsRefusedAndTheFileKept() {
		var layout = """<Layout name="main" columns="4" rows="4"><Placement widget="number" output="cpu.value" x="0" y="0" w="1" h="1" /></Layout>""";
		this.Write("layouts/main.xml", layout);
		using (var store = new DefinitionStore(this.folder, DefinitionStoreTests.Kit)) {
			store.Load();
			var placement = store.Layouts["main"].Placements[0];

			Assert.Throws<DefinitionException>(() => {
				store.Arrange("main", [new Placement { Widget = placement.Widget, Provider = placement.Provider, Output = placement.Output, X = 3, Y = 0, W = 2, H = 1, Settings = placement.Settings }]);
			});
			Assert.Equal(layout, File.ReadAllText(Path.Combine(this.folder, "layouts", "main.xml")));
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private static Task NextChange(DefinitionStore store) {
		var changed = new TaskCompletionSource();
		store.Changed += () => {
			changed.TrySetResult();
		};
		return changed.Task;
	}

	private void WriteProvider(String file, String name) {
		this.Write($"providers/{file}", $"""
			<Provider name="{name}">
				<Output name="value" shape="Metric" />
				<Implementation type="command" interval="1s"><Command program="echo" /><Fill output="value"><Value>1</Value></Fill></Implementation>
			</Provider>
			""");
	}

	private void Write(String relative, String content) {
		var path = Path.Combine(this.folder, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
