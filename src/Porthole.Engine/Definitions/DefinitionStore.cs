using System.Xml.Linq;
using Porthole.Engine.Layouts;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Engine.Definitions;

/// <summary>
/// Every definition in the data folder: loaded at startup, validated, and followed as files are added, edited or
/// deleted. A file that breaks keeps its last good version in use.
/// </summary>
public sealed class DefinitionStore : IDisposable {
	private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);
	private static readonly String[] Kinds = ["providers", "widgets", "layouts"];

	private readonly String folder;
	private readonly KitRegistry kit;
	private readonly Lock gate = new Lock();
	private readonly Dictionary<String, Timer> pending = [];
	private readonly Dictionary<String, String> namesByFile = [];
	private Dictionary<String, Provider> providers = [];
	private Dictionary<String, Widget> widgets = [];
	private Dictionary<String, Layout> layouts = [];
	private Dictionary<String, DefinitionError> errors = [];
	private FileSystemWatcher? watcher;

	/// <summary>
	/// Creates a store over a data folder.
	/// </summary>
	/// <param name="folder">
	/// The data folder, holding <c>providers/</c>, <c>widgets/</c> and <c>layouts/</c>.
	/// </param>
	/// <param name="kit">
	/// What widgets are checked against.
	/// </param>
	public DefinitionStore(String folder, KitRegistry kit) {
		ArgumentNullException.ThrowIfNull(folder);
		ArgumentNullException.ThrowIfNull(kit);

		this.folder = folder;
		this.kit = kit;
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
	/// The loaded widgets, by name.
	/// </summary>
	public IReadOnlyDictionary<String, Widget> Widgets {
		get {
			return this.widgets;
		}
	}

	/// <summary>
	/// The loaded layouts, by name.
	/// </summary>
	public IReadOnlyDictionary<String, Layout> Layouts {
		get {
			return this.layouts;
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
		foreach (var kind in DefinitionStore.Kinds) {
			var kindFolder = Path.Combine(this.folder, kind);
			if (!Directory.Exists(kindFolder)) {
				continue;
			}
			foreach (var file in Directory.EnumerateFiles(kindFolder, "*.xml")) {
				this.Reload(file, false);
			}
		}
	}

	/// <summary>
	/// Starts following changes on disk.
	/// </summary>
	public void Watch() {
		foreach (var kind in DefinitionStore.Kinds) {
			Directory.CreateDirectory(Path.Combine(this.folder, kind));
		}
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

	/// <summary>
	/// Writes new cells for a layout's placements into its file, adds the placements that follow the file's own, and
	/// loads it. Everything else in the file stays as it was written.
	/// </summary>
	/// <param name="layout">
	/// The layout's name.
	/// </param>
	/// <param name="placements">
	/// Its placements in the file's order, each with its new cells, then any added ones.
	/// </param>
	/// <exception cref="DefinitionException">
	/// A placement no longer fits the grid; the file is left as it was.
	/// </exception>
	public void Arrange(String layout, IReadOnlyList<Placement> placements) {
		ArgumentNullException.ThrowIfNull(layout);
		ArgumentNullException.ThrowIfNull(placements);

		String file;
		lock (this.gate) {
			file = this.namesByFile.First((entry) => {
				return entry.Value == layout && Path.GetFileName(Path.GetDirectoryName(entry.Key)) == "layouts";
			}).Key;
		}
		var document = XDocument.Load(file, LoadOptions.PreserveWhitespace);
		var elements = document.Root!.Elements("Placement").ToList();
		if (placements.Count < elements.Count) {
			throw new ArgumentException($"The layout has {elements.Count} placements, more than {placements.Count}.", nameof(placements));
		}
		// An added placement follows the last one, indented as it is.
		var indent = (elements.LastOrDefault()?.PreviousNode as XText)?.Value ?? "\n  ";
		foreach (var added in placements.Skip(elements.Count)) {
			var element = new XElement("Placement",
				new XAttribute("widget", added.Widget),
				new XAttribute("output", $"{added.Provider}.{added.Output}"),
				added.Settings.Select((setting) => {
					return new XElement("Setting", new XAttribute("name", setting.Key), setting.Value);
				})
			);
			if (elements.LastOrDefault() is XElement last) {
				last.AddAfterSelf(new XText(indent), element);
			} else {
				document.Root!.AddFirst(new XText(indent), element);
			}
			elements.Add(element);
		}
		for (var index = 0; index < elements.Count; index++) {
			elements[index].SetAttributeValue("x", placements[index].X);
			elements[index].SetAttributeValue("y", placements[index].Y);
			elements[index].SetAttributeValue("w", placements[index].W);
			elements[index].SetAttributeValue("h", placements[index].H);
		}
		var xml = document.ToString(SaveOptions.DisableFormatting);
		Layout.Parse(xml, file);
		// A temporary file the watcher ignores, then a rename, so a crash never leaves half a layout behind.
		var temporary = file + ".tmp";
		File.WriteAllText(temporary, xml);
		File.Move(temporary, file, true);
		this.Reload(file, true);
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
		if (!DefinitionStore.Kinds.Contains(Path.GetFileName(Path.GetDirectoryName(file)))) {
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
			var errors = new Dictionary<String, DefinitionError>(this.errors);
			errors.Remove(file);
			switch (Path.GetFileName(Path.GetDirectoryName(file))) {
				case "providers":
					this.providers = this.Replace(this.providers, file, errors, (xml) => {
						return Provider.Parse(xml, file);
					}, (provider) => {
						return provider.Name;
					});
					break;
				case "widgets":
					this.widgets = this.Replace(this.widgets, file, errors, (xml) => {
						return Widget.Parse(xml, file, this.kit);
					}, (widget) => {
						return widget.Name;
					});
					break;
				default:
					this.layouts = this.Replace(this.layouts, file, errors, (xml) => {
						return Layout.Parse(xml, file);
					}, (layout) => {
						return layout.Name;
					});
					break;
			}
			this.errors = errors;
		}
		if (notify) {
			this.Changed?.Invoke();
		}
	}

	// Returns a new dictionary rather than changing the one readers may be enumerating on another thread.
	private Dictionary<String, T> Replace<T>(Dictionary<String, T> current, String file, Dictionary<String, DefinitionError> errors, Func<String, T> parse, Func<T, String> name) {
		var definitions = new Dictionary<String, T>(current);
		if (!File.Exists(file)) {
			if (this.namesByFile.Remove(file, out var removed)) {
				definitions.Remove(removed);
			}
			return definitions;
		}
		try {
			var definition = parse(File.ReadAllText(file));
			if (this.namesByFile.TryGetValue(file, out var previousName) && previousName != name(definition)) {
				definitions.Remove(previousName);
			}
			definitions[name(definition)] = definition;
			this.namesByFile[file] = name(definition);
		} catch (DefinitionException error) {
			errors[file] = new DefinitionError(file, error.Line, error.Message);
		} catch (IOException error) {
			errors[file] = new DefinitionError(file, 0, error.Message);
		}
		return definitions;
	}
}
