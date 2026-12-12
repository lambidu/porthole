using System.Text.Json;

namespace Porthole.Engine.Widgets;

/// <summary>
/// Keeps each placement's view state, what was changed on it from the Display such as its pins, as a JSON file per
/// placement in a folder of its own, apart from the definitions. Each file is read once and then served from memory.
/// </summary>
public sealed class ViewStateStore {
	private readonly String folder;
	private readonly Lock gate = new Lock();
	private readonly Dictionary<String, String[]> pins = [];

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="folder">
	/// The folder the files are kept in; created on the first save.
	/// </param>
	public ViewStateStore(String folder) {
		ArgumentNullException.ThrowIfNull(folder);

		this.folder = folder;
	}

	/// <summary>
	/// Raised with a placement's name after its view state is saved.
	/// </summary>
	public event Action<String>? Changed;

	/// <summary>
	/// The keys pinned on a placement.
	/// </summary>
	/// <param name="placement">
	/// The placement's name in the store, such as <c>docker.containers.container-groups</c>.
	/// </param>
	/// <returns>
	/// The pinned keys, or none when nothing was saved.
	/// </returns>
	public IReadOnlyList<String> Pins(String placement) {
		var path = this.PathOf(placement);
		lock (this.gate) {
			if (!this.pins.TryGetValue(placement, out var kept)) {
				kept = File.Exists(path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(path))?.Pins ?? [] : [];
				this.pins[placement] = kept;
			}
			return kept;
		}
	}

	/// <summary>
	/// Saves the keys pinned on a placement, replacing those saved before.
	/// </summary>
	/// <param name="placement">
	/// The placement's name in the store.
	/// </param>
	/// <param name="pins">
	/// The pinned keys.
	/// </param>
	public void SavePins(String placement, IEnumerable<String> pins) {
		ArgumentNullException.ThrowIfNull(pins);

		var path = this.PathOf(placement);
		lock (this.gate) {
			Directory.CreateDirectory(this.folder);
			// A temporary file and a rename, so a crash never leaves half a file behind.
			var temporary = path + ".tmp";
			String[] kept = [.. pins];
			File.WriteAllText(temporary, JsonSerializer.Serialize(new State { Pins = kept }));
			File.Move(temporary, path, true);
			this.pins[placement] = kept;
		}
		this.Changed?.Invoke(placement);
	}

	private String PathOf(String placement) {
		ArgumentException.ThrowIfNullOrWhiteSpace(placement);

		if (placement.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || placement.Contains("..", StringComparison.Ordinal)) {
			throw new ArgumentException($"'{placement}' is not a placement name.", nameof(placement));
		}
		return Path.Combine(this.folder, placement + ".json");
	}

	private sealed class State {
		public String[] Pins { get; set; } = [];
	}
}
