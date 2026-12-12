using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;

namespace Porthole.Admin;

/// <summary>
/// One provider tried out live: it runs while the page is open, and each output shows its value or error beside the
/// text it was read from.
/// </summary>
public sealed partial class ProviderPage : ComponentBase, IDisposable {
	private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

	private readonly DefinitionStore store;
	private readonly ProviderHost host;
	private readonly ToolPath tools;
	private readonly ConcurrentDictionary<String, OutputState> states = [];
	private List<IDisposable> subscriptions = [];
	private Provider? watched;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// The loaded providers.
	/// </param>
	/// <param name="host">
	/// Runs the provider while the page is open.
	/// </param>
	/// <param name="tools">
	/// Where commands are looked for, to tell which implementation fits this machine.
	/// </param>
	public ProviderPage(DefinitionStore store, ProviderHost host, ToolPath tools) {
		this.store = store;
		this.host = host;
		this.tools = tools;
	}

	/// <summary>
	/// The provider's name, from the address.
	/// </summary>
	[Parameter]
	public String Name { get; set; } = String.Empty;

	/// <summary>
	/// The provider, or null when none of that name loaded.
	/// </summary>
	public Provider? Provider {
		get {
			return this.store.Providers.GetValueOrDefault(this.Name);
		}
	}

	/// <summary>
	/// The implementation that fits this machine, or null when none does.
	/// </summary>
	public Implementation? Implementation {
		get {
			return this.Provider?.Pick(ProviderHost.CurrentOs, this.tools);
		}
	}

	/// <summary>
	/// Each distinct text the outputs were last read from, with the outputs read from it.
	/// </summary>
	public IReadOnlyList<Raw> RawData {
		get {
			return [.. this.states.Values.Where((state) => {
				return state.Raw is not null;
			}).OrderBy((state) => {
				return state.Output.Name;
			}, StringComparer.Ordinal).GroupBy((state) => {
				return state.Raw!;
			}).Select((group) => {
				return new Raw(group.Key, [.. group.Select((state) => {
					return state.Output.Name;
				})]);
			})];
		}
	}

	/// <summary>
	/// Each Table output's latest rows, as JSON.
	/// </summary>
	public IReadOnlyList<Rows> Tables {
		get {
			return [.. this.states.Values.Where((state) => {
				return state.Rows is not null;
			}).OrderBy((state) => {
				return state.Output.Name;
			}, StringComparer.Ordinal).Select((state) => {
				return new Rows(state.Output.Name, JsonSerializer.Serialize(state.Rows, ProviderPage.Indented));
			})];
		}
	}

	/// <summary>
	/// What is known about one output right now.
	/// </summary>
	/// <param name="output">
	/// The output's name.
	/// </param>
	/// <returns>
	/// Its state, or null before the provider has reported it.
	/// </returns>
	public OutputState? StateOf(String output) {
		return this.states.GetValueOrDefault(output);
	}

	/// <inheritdoc />
	public void Dispose() {
		this.store.Changed -= this.Reload;
		this.Unsubscribe();
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.Reload;
	}

	/// <inheritdoc />
	protected override void OnParametersSet() {
		this.Watch();
	}

	// Subscribing is what keeps the provider running, so its page shows live data even when no layout uses it.
	// A changed definition is a new provider, subscribed to afresh.
	private void Watch() {
		var provider = this.Provider;
		if (ReferenceEquals(provider, this.watched)) {
			return;
		}
		this.Unsubscribe();
		this.watched = provider;
		if (provider is not null) {
			this.subscriptions = [.. provider.Outputs.Select((output) => {
				return this.host.Subscribe(provider.Name, output.Name, (state) => {
					this.states[state.Output.Name] = state;
					_ = this.InvokeAsync(this.StateHasChanged);
				});
			})];
		}
		_ = this.InvokeAsync(this.StateHasChanged);
	}

	private void Reload() {
		_ = this.InvokeAsync(this.Watch);
	}

	private void Unsubscribe() {
		foreach (var subscription in this.subscriptions) {
			subscription.Dispose();
		}
		this.subscriptions = [];
		this.states.Clear();
	}

	/// <summary>
	/// A text the provider read, and the outputs read from it.
	/// </summary>
	/// <param name="Text">
	/// The text as it was read.
	/// </param>
	/// <param name="Outputs">
	/// The outputs read from it.
	/// </param>
	public sealed record Raw(String Text, IReadOnlyList<String> Outputs);

	/// <summary>
	/// A Table output's rows, as JSON.
	/// </summary>
	/// <param name="Output">
	/// The output's name.
	/// </param>
	/// <param name="Text">
	/// Its rows, indented.
	/// </param>
	public sealed record Rows(String Output, String Text);
}
