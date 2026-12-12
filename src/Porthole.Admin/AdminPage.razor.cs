using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Porthole.Display;
using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Admin;

/// <summary>
/// The Admin's layout page: the layout the Display shows, previewed at the device's size, a gallery of the installed
/// widgets to drag onto it, and its unsaved changes saved to the layout's file or thrown away.
/// </summary>
public sealed partial class AdminPage : ComponentBase, IAsyncDisposable {
	private readonly DefinitionStore store;
	private readonly DisplayOptions options;
	private readonly LayoutDraft draft;
	private readonly Screen screen;
	private readonly IJSRuntime js;
	private String? error;
	private IJSObjectReference? module;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// Where the layout comes from, and where it is saved.
	/// </param>
	/// <param name="options">
	/// Which layout the Display shows.
	/// </param>
	/// <param name="draft">
	/// The changes made in the preview and not yet saved.
	/// </param>
	/// <param name="screen">
	/// The device's screen, which the preview draws at.
	/// </param>
	/// <param name="js">
	/// Lets the gallery's widgets be dragged into the preview.
	/// </param>
	public AdminPage(DefinitionStore store, DisplayOptions options, LayoutDraft draft, Screen screen, IJSRuntime js) {
		this.store = store;
		this.options = options;
		this.draft = draft;
		this.screen = screen;
		this.js = js;
	}

	/// <summary>
	/// The layout edited, or null when there is none of that name.
	/// </summary>
	public Layout? Layout {
		get {
			return this.store.Layouts.GetValueOrDefault(this.options.Layout);
		}
	}

	/// <summary>
	/// Whether a placement was moved or resized since the layout was last saved.
	/// </summary>
	public Boolean Unsaved {
		get {
			return this.draft.Placements is not null;
		}
	}

	/// <summary>
	/// The line under the title: the layout's name and how to edit it, or why saving failed.
	/// </summary>
	public String Status {
		get {
			if (this.Layout is null) {
				return $"There is no layout named '{this.options.Layout}'.";
			}
			return this.error ?? $"{this.options.Layout} · Drag a widget to move it, or its corner to resize it.";
		}
	}

	/// <summary>
	/// The preview's size and scale: it draws at the device's screen, scaled to fit the editor's 1280×800 frame.
	/// </summary>
	public String PreviewStyle {
		get {
			var scale = Math.Min(1280.0 / this.screen.Width, 800.0 / this.screen.Height);
			return String.Create(CultureInfo.InvariantCulture, $"width: {this.screen.Width}px; height: {this.screen.Height}px; transform: scale({scale:0.####})");
		}
	}

	/// <summary>
	/// The installed widgets, by name.
	/// </summary>
	public IEnumerable<Widget> Widgets {
		get {
			return this.store.Widgets.Values.OrderBy((widget) => {
				return widget.Name;
			}, StringComparer.OrdinalIgnoreCase);
		}
	}

	/// <summary>
	/// The widget dropped from the gallery and waiting for an output, or null.
	/// </summary>
	public LayoutDraft.DroppedWidget? Dropped {
		get {
			return this.draft.Dropped;
		}
	}

	/// <summary>
	/// The outputs the dropped widget can show: every output of the shape it accepts, with its provider's name.
	/// </summary>
	public IEnumerable<(String Provider, Output Output)> Outputs {
		get {
			if (this.Dropped is null || !this.store.Widgets.TryGetValue(this.Dropped.Widget, out var widget)) {
				return [];
			}
			return this.store.Providers.Values.OrderBy((provider) => {
				return provider.Name;
			}, StringComparer.OrdinalIgnoreCase).SelectMany((provider) => {
				return provider.Outputs.Where((output) => {
					return output.Shape == widget.Accepts;
				}).Select((output) => {
					return (provider.Name, output);
				});
			});
		}
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync() {
		this.store.Changed -= this.Redraw;
		this.draft.Changed -= this.Redraw;
		this.screen.Changed -= this.Redraw;
		if (this.module is not null) {
			try {
				await this.module.DisposeAsync();
			} catch (JSDisconnectedException) {
			}
		}
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.Redraw;
		this.draft.Changed += this.Redraw;
		this.screen.Changed += this.Redraw;
	}

	/// <inheritdoc />
	protected override async Task OnAfterRenderAsync(Boolean firstRender) {
		if (firstRender) {
			this.module = await this.js.InvokeAsync<IJSObjectReference>("import", "./_content/Porthole.Admin/admin.js");
			await this.module.InvokeVoidAsync("gallery");
		}
	}

	private void Bind(String provider, String output) {
		var placements = this.draft.Placements ?? this.Layout?.Placements ?? [];
		this.draft.Bind(placements, provider, output);
	}

	private void CancelDrop() {
		this.draft.Cancel();
	}

	private void Save() {
		try {
			this.store.Arrange(this.options.Layout, this.draft.Placements!);
			this.error = null;
			this.draft.Clear();
		} catch (DefinitionException failure) {
			this.error = failure.Message;
		}
	}

	private void Discard() {
		this.error = null;
		this.draft.Clear();
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
