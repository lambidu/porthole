using Porthole.Engine.Definitions;

namespace Porthole.Engine.Providers;

/// <summary>
/// Runs a runner for every provider that something shows, and only those: the first subscriber to one of its
/// outputs starts it, the last one to leave stops it, and an edit to its definition restarts it. A provider that
/// needs approval runs only once this version of it is approved.
/// </summary>
public sealed class ProviderHost : IAsyncDisposable {
	/// <summary>
	/// The error every output of a provider carries while it waits for approval.
	/// </summary>
	public const String Unapproved = "Waiting for approval in the Admin.";

	private readonly DefinitionStore store;
	private readonly ApprovalStore approvals;
	private readonly ToolPath tools;
	private readonly String os;
	private readonly Lock gate = new Lock();
	private readonly Dictionary<String, List<Subscription>> subscribers = [];
	private readonly Dictionary<String, Running> running = [];

	/// <summary>
	/// Creates the host and follows the store's changes.
	/// </summary>
	/// <param name="store">
	/// Where provider definitions come from.
	/// </param>
	/// <param name="approvals">
	/// Which providers that run commands or take actions the owner has approved.
	/// </param>
	/// <param name="tools">
	/// Where programs and required tools are looked for.
	/// </param>
	/// <param name="os">
	/// This machine's OS: <c>linux</c>, <c>windows</c> or <c>macos</c>.
	/// </param>
	public ProviderHost(DefinitionStore store, ApprovalStore approvals, ToolPath tools, String os) {
		ArgumentNullException.ThrowIfNull(store);
		ArgumentNullException.ThrowIfNull(approvals);
		ArgumentNullException.ThrowIfNull(tools);

		this.store = store;
		this.approvals = approvals;
		this.tools = tools;
		this.os = os;
		this.store.Changed += this.OnDefinitionsChanged;
		this.approvals.Changed += this.OnDefinitionsChanged;
	}

	/// <summary>
	/// This machine's OS as implementations name it.
	/// </summary>
	public static String CurrentOs {
		get {
			if (OperatingSystem.IsWindows()) {
				return "windows";
			}
			return OperatingSystem.IsMacOS() ? "macos" : "linux";
		}
	}

	/// <summary>
	/// Whether a provider's runner is running.
	/// </summary>
	/// <param name="provider">
	/// The provider's name.
	/// </param>
	/// <returns>
	/// True while it runs.
	/// </returns>
	public Boolean IsRunning(String provider) {
		lock (this.gate) {
			return this.running.ContainsKey(provider);
		}
	}

	/// <summary>
	/// Follows one output, starting its provider if nothing else shows it yet. The callback is called at once with
	/// the output's current state, then on every change, on the runner's thread.
	/// </summary>
	/// <param name="provider">
	/// The provider's name.
	/// </param>
	/// <param name="output">
	/// The output's name.
	/// </param>
	/// <param name="changed">
	/// Called with the output's state.
	/// </param>
	/// <returns>
	/// Disposing it stops following the output.
	/// </returns>
	public IDisposable Subscribe(String provider, String output, Action<OutputState> changed) {
		var subscription = new Subscription(this, provider, output, changed);
		OutputState? current = null;
		lock (this.gate) {
			if (!this.subscribers.TryGetValue(provider, out var list)) {
				list = [];
				this.subscribers[provider] = list;
			}
			list.Add(subscription);
			this.EnsureRunning(provider);
			if (this.running.TryGetValue(provider, out var entry)) {
				entry.Runner.Outputs.TryGetValue(output, out current);
			} else {
				current = this.Waiting(provider).FirstOrDefault((state) => {
					return state.Output.Name == output;
				});
			}
		}
		if (current is not null) {
			changed(current);
		}
		return subscription;
	}

	/// <summary>
	/// Runs an action of a running provider, then fetches at once so subscribers see its effect.
	/// </summary>
	/// <param name="provider">
	/// The provider's name.
	/// </param>
	/// <param name="action">
	/// The action's name.
	/// </param>
	/// <param name="arguments">
	/// Its arguments, by param name.
	/// </param>
	/// <returns>
	/// A task that completes when the action has run.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	/// The provider is not running, or the action failed.
	/// </exception>
	public async Task Run(String provider, String action, IReadOnlyDictionary<String, String> arguments) {
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentNullException.ThrowIfNull(action);
		ArgumentNullException.ThrowIfNull(arguments);

		Runner? runner;
		lock (this.gate) {
			runner = this.running.GetValueOrDefault(provider)?.Runner;
		}
		if (runner is null) {
			throw new InvalidOperationException($"'{provider}' is not running.");
		}
		await runner.RunAction(action, arguments).ConfigureAwait(false);
		await runner.Fetch(DateTimeOffset.Now).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync() {
		this.store.Changed -= this.OnDefinitionsChanged;
		this.approvals.Changed -= this.OnDefinitionsChanged;
		List<Running> stopping;
		lock (this.gate) {
			stopping = [.. this.running.Values];
			this.running.Clear();
		}
		foreach (var entry in stopping) {
			await entry.Stop().ConfigureAwait(false);
		}
	}

	private void Unsubscribe(Subscription subscription) {
		Running? stopping = null;
		lock (this.gate) {
			if (this.subscribers.TryGetValue(subscription.Provider, out var list)) {
				list.Remove(subscription);
				if (list.Count == 0) {
					this.subscribers.Remove(subscription.Provider);
					if (this.running.Remove(subscription.Provider, out var entry)) {
						stopping = entry;
					}
				}
			}
		}
		_ = stopping?.Stop();
	}

	private void OnDefinitionsChanged() {
		var stopping = new List<Running>();
		var waiting = new List<(Subscription Target, OutputState State)>();
		lock (this.gate) {
			foreach (var (provider, list) in this.subscribers) {
				this.store.Providers.TryGetValue(provider, out var definition);
				if (this.running.TryGetValue(provider, out var entry) && (!ReferenceEquals(entry.Runner.Provider, definition) || !this.approvals.Covers(definition!))) {
					this.running.Remove(provider);
					stopping.Add(entry);
				}
				this.EnsureRunning(provider);
				foreach (var state in this.Waiting(provider)) {
					waiting.AddRange(list.Where((target) => {
						return target.Output == state.Output.Name;
					}).Select((target) => {
						return (target, state);
					}));
				}
			}
		}
		foreach (var entry in stopping) {
			_ = entry.Stop();
		}
		foreach (var (target, state) in waiting) {
			target.Changed(state);
		}
	}

	// What a provider that is loaded but not approved tells those showing it, or nothing when it is running or gone.
	private IEnumerable<OutputState> Waiting(String provider) {
		if (this.running.ContainsKey(provider) || !this.store.Providers.TryGetValue(provider, out var definition) || this.approvals.Covers(definition)) {
			return [];
		}
		return definition.Outputs.Select((output) => {
			return new OutputState(output, Freshness.Waiting, null, ProviderHost.Unapproved, []);
		});
	}

	private void EnsureRunning(String provider) {
		if (this.running.ContainsKey(provider) || !this.store.Providers.TryGetValue(provider, out var definition) || !this.approvals.Covers(definition)) {
			return;
		}
		var runner = new Runner(definition, this.tools, this.os);
		runner.Changed += (state) => {
			List<Subscription> targets;
			lock (this.gate) {
				if (!this.running.TryGetValue(provider, out var current) || current.Runner != runner || !this.subscribers.TryGetValue(provider, out var list)) {
					return;
				}
				targets = [.. list];
			}
			foreach (var target in targets) {
				if (target.Output == state.Output.Name) {
					target.Changed(state);
				}
			}
		};
		var cancellation = new CancellationTokenSource();
		this.running[provider] = new Running(runner, cancellation, Task.Run(() => {
			return runner.Run(cancellation.Token);
		}));
	}

	private sealed record Running(Runner Runner, CancellationTokenSource Cancellation, Task Task) {
		public async Task Stop() {
			await this.Cancellation.CancelAsync().ConfigureAwait(false);
			await this.Task.ConfigureAwait(false);
			this.Cancellation.Dispose();
		}
	}

	private sealed class Subscription : IDisposable {
		private readonly ProviderHost host;
		private Boolean disposed;

		public Subscription(ProviderHost host, String provider, String output, Action<OutputState> changed) {
			this.host = host;
			this.Provider = provider;
			this.Output = output;
			this.Changed = changed;
		}

		public String Provider { get; }

		public String Output { get; }

		public Action<OutputState> Changed { get; }

		public void Dispose() {
			if (this.disposed) {
				return;
			}
			this.disposed = true;
			this.host.Unsubscribe(this);
		}
	}
}
