using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Themes;

namespace Porthole.Display;

/// <summary>
/// The page the device shows: one layout, full screen, redrawn whenever a definition changes on disk.
/// </summary>
public sealed partial class DisplayPage : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly DisplayOptions options;
	private readonly ThemeCompiler themes;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// Where the layout comes from.
	/// </param>
	/// <param name="options">
	/// Which layout to show.
	/// </param>
	/// <param name="themes">
	/// Where the layout's theme comes from.
	/// </param>
	public DisplayPage(DefinitionStore store, DisplayOptions options, ThemeCompiler themes) {
		this.store = store;
		this.options = options;
		this.themes = themes;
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
	/// The name of the layout's theme; <c>default</c> when it names none.
	/// </summary>
	public String ThemeName {
		get {
			return this.Layout?.Theme ?? "default";
		}
	}

	/// <summary>
	/// The layout's compiled theme, or null when there is no such theme.
	/// </summary>
	public Theme? Theme {
		get {
			return this.themes.Find(this.ThemeName);
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this.store.Changed -= this.OnDefinitionsChanged;
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.OnDefinitionsChanged;
	}

	private void OnDefinitionsChanged() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
