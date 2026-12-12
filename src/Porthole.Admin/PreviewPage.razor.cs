using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Porthole.Display;
using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Themes;

namespace Porthole.Admin;

/// <summary>
/// The layout the Display shows, drawn as the Display draws it and in its theme alone, with a frame over each
/// placement that moves and resizes it one cell at a time. The Admin shows it in a frame of the device's size.
/// </summary>
public sealed partial class PreviewPage : ComponentBase, IAsyncDisposable {
	private readonly DefinitionStore store;
	private readonly DisplayOptions options;
	private readonly ThemeCompiler themes;
	private readonly LayoutDraft draft;
	private readonly IJSRuntime js;
	private readonly DotNetObjectReference<PreviewPage> self;
	private ElementReference grid;
	private IJSObjectReference? module;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// Where the layout comes from.
	/// </param>
	/// <param name="options">
	/// Which layout the Display shows.
	/// </param>
	/// <param name="themes">
	/// Where the layout's theme comes from.
	/// </param>
	/// <param name="draft">
	/// The moves not yet saved.
	/// </param>
	/// <param name="js">
	/// Runs the dragging in the browser.
	/// </param>
	public PreviewPage(DefinitionStore store, DisplayOptions options, ThemeCompiler themes, LayoutDraft draft, IJSRuntime js) {
		this.store = store;
		this.options = options;
		this.themes = themes;
		this.draft = draft;
		this.js = js;
		this.self = DotNetObjectReference.Create(this);
	}

	/// <summary>
	/// The layout shown, or null when there is none of that name.
	/// </summary>
	public Layout? Layout {
		get {
			return this.store.Layouts.GetValueOrDefault(this.options.Layout);
		}
	}

	/// <summary>
	/// The placements as they are drawn: with the unsaved moves, if there are any.
	/// </summary>
	public IReadOnlyList<Placement> Placements {
		get {
			return this.draft.Placements ?? this.Layout?.Placements ?? [];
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
	/// The name of the layout's theme; <c>default</c> when it names none.
	/// </summary>
	public String ThemeName {
		get {
			return this.Layout?.Theme ?? "default";
		}
	}

	/// <summary>
	/// The version of the layout's compiled theme, so its link changes when the theme does.
	/// </summary>
	public String ThemeVersion {
		get {
			return this.themes.Find(this.ThemeName)?.Version ?? String.Empty;
		}
	}

	/// <summary>
	/// Takes a placement's new cells from the browser once it is dropped.
	/// </summary>
	/// <param name="index">
	/// The placement's position in the layout.
	/// </param>
	/// <param name="x">
	/// The first column, counted from 0.
	/// </param>
	/// <param name="y">
	/// The first row, counted from 0.
	/// </param>
	/// <param name="w">
	/// The width, in cells.
	/// </param>
	/// <param name="h">
	/// The height, in cells.
	/// </param>
	[JSInvokable]
	public void Moved(Int32 index, Int32 x, Int32 y, Int32 w, Int32 h) {
		this.draft.Move(this.Placements, index, x, y, w, h);
	}

	/// <summary>
	/// Takes a widget dropped from the gallery, to wait on the cell it was dropped on until it is given an output.
	/// </summary>
	/// <param name="widget">
	/// The widget's name.
	/// </param>
	/// <param name="x">
	/// The column it was dropped on, counted from 0.
	/// </param>
	/// <param name="y">
	/// The row it was dropped on, counted from 0.
	/// </param>
	[JSInvokable]
	public void Drop(String widget, Int32 x, Int32 y) {
		if (this.Layout is Layout layout) {
			this.draft.Drop(this.Placements, layout.Columns, layout.Rows, widget, x, y);
		}
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync() {
		this.store.Changed -= this.Redraw;
		this.draft.Changed -= this.Redraw;
		this.self.Dispose();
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
	}

	/// <inheritdoc />
	protected override async Task OnAfterRenderAsync(Boolean firstRender) {
		if (this.module is null && this.Layout is not null) {
			this.module = await this.js.InvokeAsync<IJSObjectReference>("import", "./_content/Porthole.Admin/admin.js");
			await this.module.InvokeVoidAsync("arrange", this.grid, this.self);
		}
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
