using Porthole.Engine.Providers;

namespace Porthole.Engine.Widgets;

/// <summary>
/// What one placement on one Display remembers between taps: the groups that are open, the keys that are pinned, and
/// a destructive action waiting for its second tap.
/// </summary>
public sealed class WidgetContext {
	private static readonly TimeSpan ConfirmFor = TimeSpan.FromSeconds(3);

	private readonly HashSet<String> open = [];
	private readonly SortedSet<String> pinned = new SortedSet<String>(StringComparer.Ordinal);
	private String? confirming;
	private DateTimeOffset confirmUntil;

	/// <summary>
	/// Creates the context.
	/// </summary>
	/// <param name="receiver">
	/// The component that handles the widget's clicks and redraws after them.
	/// </param>
	public WidgetContext(Object receiver) {
		this.Receiver = receiver;
	}

	/// <summary>
	/// The component that handles the widget's clicks.
	/// </summary>
	public Object Receiver { get; }

	/// <summary>
	/// Runs a tapped action with the arguments resolved for the tapped element, and its key for <see cref="Tap" />.
	/// </summary>
	public Func<ActionCall, IReadOnlyDictionary<String, String>, String, Task> Run { get; init; } = (call, arguments, key) => {
		return Task.CompletedTask;
	};

	/// <summary>
	/// Whether a group is open.
	/// </summary>
	/// <param name="key">
	/// The group's key.
	/// </param>
	/// <returns>
	/// True when it is open.
	/// </returns>
	public Boolean IsOpen(String key) {
		return this.open.Contains(key);
	}

	/// <summary>
	/// Every open key, as the data context's <c>open</c> reads it: <c>open[key]</c> is true.
	/// </summary>
	public IReadOnlyDictionary<String, Object?> Open {
		get {
			return this.open.ToDictionary((key) => {
				return key;
			}, (key) => {
				return (Object?)true;
			});
		}
	}

	/// <summary>
	/// Opens a closed group or closes an open one.
	/// </summary>
	/// <param name="key">
	/// The group's key.
	/// </param>
	public void Toggle(String key) {
		if (!this.open.Remove(key)) {
			this.open.Add(key);
		}
	}

	/// <summary>
	/// Receives every pin when one is pinned or unpinned, so they can be kept.
	/// </summary>
	public Action<IReadOnlyCollection<String>> PinsChanged { get; init; } = (pins) => {
	};

	/// <summary>
	/// Whether a key is pinned.
	/// </summary>
	/// <param name="key">
	/// The key, such as a group's.
	/// </param>
	/// <returns>
	/// True when it is pinned.
	/// </returns>
	public Boolean IsPinned(String key) {
		return this.pinned.Contains(key);
	}

	/// <summary>
	/// Every pinned key, as the data context's <c>pinned</c> reads it: <c>pinned[key]</c> is true.
	/// </summary>
	public IReadOnlyDictionary<String, Object?> Pinned {
		get {
			return this.pinned.ToDictionary((key) => {
				return key;
			}, (key) => {
				return (Object?)true;
			});
		}
	}

	/// <summary>
	/// Pins a key, or unpins a pinned one, and reports the pins.
	/// </summary>
	/// <param name="key">
	/// The key, such as a group's.
	/// </param>
	public void Pin(String key) {
		if (!this.pinned.Remove(key)) {
			this.pinned.Add(key);
		}
		this.PinsChanged([.. this.pinned]);
	}

	/// <summary>
	/// Sets the pins to those kept, without reporting them; a pin removed elsewhere is dropped.
	/// </summary>
	/// <param name="keys">
	/// The kept pins.
	/// </param>
	public void Restore(IEnumerable<String> keys) {
		ArgumentNullException.ThrowIfNull(keys);

		this.pinned.Clear();
		this.pinned.UnionWith(keys);
	}

	/// <summary>
	/// Records a tap on an action and says whether to run it: a destructive one runs only on a second tap within
	/// 3 s.
	/// </summary>
	/// <param name="key">
	/// The action and its arguments, the same for the same element.
	/// </param>
	/// <param name="destructive">
	/// Whether the action is destructive.
	/// </param>
	/// <param name="now">
	/// The time of the tap.
	/// </param>
	/// <returns>
	/// True when the action should run.
	/// </returns>
	public Boolean Tap(String key, Boolean destructive, DateTimeOffset now) {
		if (!destructive || this.Confirming(now) == key) {
			this.confirming = null;
			return true;
		}
		this.confirming = key;
		this.confirmUntil = now + WidgetContext.ConfirmFor;
		return false;
	}

	/// <summary>
	/// The action waiting for its second tap.
	/// </summary>
	/// <param name="now">
	/// The current time.
	/// </param>
	/// <returns>
	/// Its key, or null when none is waiting.
	/// </returns>
	public String? Confirming(DateTimeOffset now) {
		return now < this.confirmUntil ? this.confirming : null;
	}
}
