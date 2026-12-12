using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Admin;

/// <summary>
/// The Admin's definitions page: every provider, widget and layout that loaded, and every file that did not.
/// </summary>
public sealed partial class DefinitionsPage : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly ToolPath tools;
	private readonly NavigationManager navigation;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// The loaded definitions and the files that failed.
	/// </param>
	/// <param name="tools">
	/// Where commands are looked for, to tell which implementation of a provider fits this machine.
	/// </param>
	/// <param name="navigation">
	/// Opens a provider's page.
	/// </param>
	public DefinitionsPage(DefinitionStore store, ToolPath tools, NavigationManager navigation) {
		this.store = store;
		this.tools = tools;
		this.navigation = navigation;
	}

	/// <summary>
	/// The files that did not load, with why.
	/// </summary>
	public IReadOnlyList<DefinitionError> Errors {
		get {
			return [.. this.store.Errors];
		}
	}

	/// <summary>
	/// The loaded providers, by name.
	/// </summary>
	public IReadOnlyList<Provider> Providers {
		get {
			return [.. this.store.Providers.Values.OrderBy((provider) => {
				return provider.Name;
			}, StringComparer.OrdinalIgnoreCase)];
		}
	}

	/// <summary>
	/// The loaded widgets, by name.
	/// </summary>
	public IReadOnlyList<Widget> Widgets {
		get {
			return [.. this.store.Widgets.Values.OrderBy((widget) => {
				return widget.Name;
			}, StringComparer.OrdinalIgnoreCase)];
		}
	}

	/// <summary>
	/// The loaded layouts, by name.
	/// </summary>
	public IReadOnlyList<Layout> Layouts {
		get {
			return [.. this.store.Layouts.Values.OrderBy((layout) => {
				return layout.Name;
			}, StringComparer.OrdinalIgnoreCase)];
		}
	}

	/// <summary>
	/// What an implementation reads, in a line.
	/// </summary>
	/// <param name="implementation">
	/// The implementation that fits this machine, or null when none does.
	/// </param>
	/// <returns>
	/// The file, the command line or the socket it reads, or that nothing fits.
	/// </returns>
	public static String Describe(Implementation? implementation) {
		return implementation?.Type switch {
			ProviderType.File => $"Reads {implementation.Path}",
			ProviderType.Command => $"Runs {String.Join(" ", [implementation.Program, .. implementation.Arguments])}",
			ProviderType.Http => $"Asks {implementation.Socket}",
			_ => "Not available on this machine",
		};
	}

	/// <summary>
	/// How often an implementation reads, in words.
	/// </summary>
	/// <param name="interval">
	/// The time between reads.
	/// </param>
	/// <returns>
	/// The interval in seconds, or in milliseconds below one second.
	/// </returns>
	public static String Interval(TimeSpan interval) {
		return interval < TimeSpan.FromSeconds(1) ? $"{interval.TotalMilliseconds:0} ms" : $"{interval.TotalSeconds:0.#} s";
	}

	/// <summary>
	/// The implementation of a provider that fits this machine.
	/// </summary>
	/// <param name="provider">
	/// The provider.
	/// </param>
	/// <returns>
	/// The implementation, or null when none fits.
	/// </returns>
	public Implementation? Implementation(Provider provider) {
		return provider.Pick(ProviderHost.CurrentOs, this.tools);
	}

	/// <inheritdoc />
	public void Dispose() {
		this.store.Changed -= this.Redraw;
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.Redraw;
	}

	private void Open(String provider) {
		this.navigation.NavigateTo($"definitions/providers/{Uri.EscapeDataString(provider)}");
	}

	private void OnRowKey(KeyboardEventArgs args, String provider) {
		if (args.Key is "Enter" or " ") {
			this.Open(provider);
		}
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
