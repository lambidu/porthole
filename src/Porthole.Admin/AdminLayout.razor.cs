using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Themes;

namespace Porthole.Admin;

/// <summary>
/// The Admin's frame around every page but the preview: its own theme, and a sidebar with a link to each page and a
/// count of the providers waiting for approval.
/// </summary>
public sealed partial class AdminLayout : LayoutComponentBase, IDisposable {
	private readonly ThemeCompiler themes;
	private readonly DefinitionStore store;
	private readonly ApprovalStore approvals;

	/// <summary>
	/// Creates the frame.
	/// </summary>
	/// <param name="themes">
	/// Where the Admin's own theme comes from.
	/// </param>
	/// <param name="store">
	/// The loaded providers.
	/// </param>
	/// <param name="approvals">
	/// What the owner has approved.
	/// </param>
	public AdminLayout(ThemeCompiler themes, DefinitionStore store, ApprovalStore approvals) {
		this.themes = themes;
		this.store = store;
		this.approvals = approvals;
	}

	/// <summary>
	/// How many providers are waiting for approval.
	/// </summary>
	public Int32 Waiting {
		get {
			return this.store.Providers.Values.Count((provider) => {
				return !this.approvals.Covers(provider);
			});
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this.store.Changed -= this.Redraw;
		this.approvals.Changed -= this.Redraw;
	}

	/// <inheritdoc />
	protected override void OnInitialized() {
		this.store.Changed += this.Redraw;
		this.approvals.Changed += this.Redraw;
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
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
