using Microsoft.AspNetCore.Components;
using Porthole.Engine.Themes;

namespace Porthole.Admin;

/// <summary>
/// The Admin's frame around every page but the preview: its own theme, and a sidebar with a link to each page.
/// </summary>
public sealed partial class AdminLayout : LayoutComponentBase {
	private readonly ThemeCompiler themes;

	/// <summary>
	/// Creates the frame.
	/// </summary>
	/// <param name="themes">
	/// Where the Admin's own theme comes from.
	/// </param>
	public AdminLayout(ThemeCompiler themes) {
		this.themes = themes;
	}

	/// <summary>
	/// The version of the Admin's compiled theme, so its link changes when the theme does.
	/// </summary>
	public String ThemeVersion {
		get {
			return this.themes.Find("admin")?.Version ?? String.Empty;
		}
	}
}
