using Porthole.Engine.Definitions;

namespace Porthole.Tests.Unit.Definitions;

/// <summary>
/// The definition store: loading every file in the data folder, reporting the broken ones, and following edits on
/// disk without a restart.
/// </summary>
public sealed class DefinitionStoreTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Valid files load; a broken one is reported with its file and skipped, and the rest still load.
	/// </summary>
	[Fact]
	public void Load_BrokenFile_IsReportedAndSkipped() {
		this.WriteProvider("cpu.xml", "cpu");
		this.Write("providers/broken.xml", "<Provider name=\"broken\"><Output shape=\"Metric\" /></Provider>");

		using (var store = new DefinitionStore(this.folder)) {
			store.Load();

			Assert.True(store.Providers.ContainsKey("cpu"));
			Assert.False(store.Providers.ContainsKey("broken"));
			var error = Assert.Single(store.Errors);
			Assert.EndsWith("broken.xml", error.File);
		}
	}

	/// <summary>
	/// A file added while the server runs is loaded, and listeners are told, so a new provider appears in the
	/// Admin without a restart.
	/// </summary>
	[Fact]
	public async Task Watch_NewFile_IsLoaded() {
		using (var store = new DefinitionStore(this.folder)) {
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
		using (var store = new DefinitionStore(this.folder)) {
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
		using (var store = new DefinitionStore(this.folder)) {
			store.Load();
			var changed = DefinitionStoreTests.NextChange(store);
			store.Watch();

			File.Delete(Path.Combine(this.folder, "providers", "cpu.xml"));

			await changed.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.False(store.Providers.ContainsKey("cpu"));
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
