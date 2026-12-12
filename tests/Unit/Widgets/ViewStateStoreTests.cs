using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Widgets;

/// <summary>
/// The view state kept for each placement on disk, so it outlives the page and the server.
/// </summary>
public sealed class ViewStateStoreTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Pins saved for a placement are read back by a store started later on the same folder.
	/// </summary>
	[Fact]
	public void Pins_Saved_AreReadByALaterStore() {
		new ViewStateStore(this.folder).SavePins("docker.containers.container-groups", ["storefront", "wiki"]);

		var pins = new ViewStateStore(this.folder).Pins("docker.containers.container-groups");

		Assert.Equal(["storefront", "wiki"], pins);
	}

	/// <summary>
	/// Pins are read from disk once and then served from memory, so redraws don't touch the disk.
	/// </summary>
	[Fact]
	public void Pins_ReadOnce_ServedFromMemory() {
		var store = new ViewStateStore(this.folder);
		store.SavePins("docker.containers.container-groups", ["storefront"]);
		File.Delete(Path.Combine(this.folder, "docker.containers.container-groups.json"));

		Assert.Equal(["storefront"], store.Pins("docker.containers.container-groups"));
	}

	/// <summary>
	/// Saving pins says which placement changed, so every Display showing it can redraw.
	/// </summary>
	[Fact]
	public void SavePins_ReportsThePlacement() {
		var store = new ViewStateStore(this.folder);
		var changed = new List<String>();
		store.Changed += (placement) => {
			changed.Add(placement);
		};

		store.SavePins("docker.containers.container-groups", ["storefront"]);

		Assert.Equal(["docker.containers.container-groups"], changed);
	}

	/// <summary>
	/// A placement that has never saved anything has no pins.
	/// </summary>
	[Fact]
	public void Pins_NothingSaved_AreEmpty() {
		Assert.Empty(new ViewStateStore(this.folder).Pins("cpu.total.metric"));
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}
}
