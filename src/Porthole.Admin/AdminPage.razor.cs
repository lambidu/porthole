using Microsoft.AspNetCore.Components;
using Porthole.Display;
using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Themes;

namespace Porthole.Admin;

/// <summary>
/// The Admin's layout page: the layout the Display shows, previewed at the device's size, with its unsaved moves saved
/// to the layout's file or thrown away.
/// </summary>
public sealed partial class AdminPage : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly DisplayOptions options;
	private readonly ThemeCompiler themes;
	private readonly LayoutDraft draft;
	private String? error;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// Where the layout comes from, and where it is saved.
	/// </param>
	/// <param name="options">
	/// Which layout the Display shows.
	/// </param>
	/// <param name="themes">
	/// Where the Admin's own theme comes from.
	/// </param>
	/// <param name="draft">
	/// The moves made in the preview and not yet saved.
	/// </param>
	public AdminPage(DefinitionStore store, DisplayOptions options, ThemeCompiler themes, LayoutDraft draft) {
		this.store = store;
		this.options = options;
		this.themes = themes;
		this.draft = draft;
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
	/// The version of the Admin's compiled theme, so its link changes when the theme does.
	/// </summary>
	public String ThemeVersion {
		get {
			return this.themes.Find("admin")?.Version ?? String.Empty;
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this.store.Changed -= this.Redraw;
		this.draft.Changed -= this.Redraw;
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.Redraw;
		this.draft.Changed += this.Redraw;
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
