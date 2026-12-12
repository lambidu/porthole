using Porthole.Engine.Providers;

namespace Porthole.Engine.Definitions;

/// <summary>
/// Every definition in the data folder: loaded at startup, validated, and followed as files are added, edited or
/// deleted. A file that breaks keeps its last good version in use.
/// </summary>
public sealed class DefinitionStore : IDisposable {
	private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);

	private readonly String folder;
	private readonly Lock gate = new Lock();
	private readonly Dictionary<String, Timer> pending = [];
	private readonly Dictionary<String, String> namesByFile = [];
	private Dictionary<String, Provider> providers = [];
	private Dictionary<String, DefinitionError> errors = [];
	private FileSystemWatcher? watcher;

	/// <summary>
	/// Creates a store over a data folder.
	/// </summary>
	/// <param name="folder">
	/// The data folder, holding <c>providers/</c>.
	/// </param>
	public DefinitionStore(String folder) {
		ArgumentNullException.ThrowIfNull(folder);

		this.folder = folder;
	}

	/// <summary>
	/// Raised after any definition was added, changed, removed or failed to load.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// The loaded providers, by name.
	/// </summary>
	public IReadOnlyDictionary<String, Provider> Providers {
		get {
			return this.providers;
		}
	}

	/// <summary>
	/// The files that could not be loaded.
	/// </summary>
	public IReadOnlyCollection<DefinitionError> Errors {
		get {
			return this.errors.Values;
		}
	}

	/// <summary>
	/// Loads every definition file.
	/// </summary>
	public void Load() {
		var providerFolder = Path.Combine(this.folder, "providers");
		if (!Directory.Exists(providerFolder)) {
			return;
		}
		foreach (var file in Directory.EnumerateFiles(providerFolder, "*.xml")) {
			this.Reload(file, false);
		}
	}

	/// <summary>
	/// Starts following changes on disk.
	/// </summary>
	public void Watch() {
		Directory.CreateDirectory(Path.Combine(this.folder, "providers"));
		this.watcher = new FileSystemWatcher(this.folder, "*.xml") {
			IncludeSubdirectories = true,
			NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
		};
		this.watcher.Created += this.OnFileEvent;
		this.watcher.Changed += this.OnFileEvent;
		this.watcher.Deleted += this.OnFileEvent;
		this.watcher.Renamed += (sender, renamed) => {
			this.Schedule(renamed.OldFullPath);
			this.Schedule(renamed.FullPath);
		};
		this.watcher.EnableRaisingEvents = true;
	}

	/// <inheritdoc />
	public void Dispose() {
		this.watcher?.Dispose();
		lock (this.gate) {
			foreach (var timer in this.pending.Values) {
				timer.Dispose();
			}
			this.pending.Clear();
		}
	}

	private void OnFileEvent(Object sender, FileSystemEventArgs change) {
		this.Schedule(change.FullPath);
	}

	private void Schedule(String file) {
		if (Path.GetFileName(Path.GetDirectoryName(file)) != "providers") {
			return;
		}
		lock (this.gate) {
			if (this.pending.TryGetValue(file, out var existing)) {
				existing.Change(DefinitionStore.Settle, Timeout.InfiniteTimeSpan);
				return;
			}
			this.pending[file] = new Timer((state) => {
				lock (this.gate) {
					if (this.pending.Remove(file, out var timer)) {
						timer.Dispose();
					}
				}
				this.Reload(file, true);
			}, null, DefinitionStore.Settle, Timeout.InfiniteTimeSpan);
		}
	}

	private void Reload(String file, Boolean notify) {
		lock (this.gate) {
			var providers = new Dictionary<String, Provider>(this.providers);
			var errors = new Dictionary<String, DefinitionError>(this.errors);
			errors.Remove(file);

			if (!File.Exists(file)) {
				if (this.namesByFile.Remove(file, out var removed)) {
					providers.Remove(removed);
				}
			} else {
				try {
					var provider = Provider.Parse(File.ReadAllText(file), file);
					if (this.namesByFile.TryGetValue(file, out var previousName) && previousName != provider.Name) {
						providers.Remove(previousName);
					}
					providers[provider.Name] = provider;
					this.namesByFile[file] = provider.Name;
				} catch (DefinitionException error) {
					errors[file] = new DefinitionError(file, error.Line, error.Message);
				} catch (IOException error) {
					errors[file] = new DefinitionError(file, 0, error.Message);
				}
			}

			this.providers = providers;
			this.errors = errors;
		}
		if (notify) {
			this.Changed?.Invoke();
		}
	}
}
