using Microsoft.AspNetCore.Components;

namespace Porthole.Admin;

/// <summary>
/// The Admin's HTML document, rendered once per page load, with its routes running interactively inside it.
/// </summary>
public sealed partial class AdminApp : ComponentBase {
	private readonly NavigationManager navigation;

	/// <summary>
	/// Creates the document.
	/// </summary>
	/// <param name="navigation">
	/// The current address, which carries the base path the Admin is served under.
	/// </param>
	public AdminApp(NavigationManager navigation) {
		this.navigation = navigation;
	}

	/// <summary>
	/// The base path the Admin is served under, ending in <c>/</c>, so Blazor's own requests stay under it.
	/// </summary>
	public String BaseHref {
		get {
			return new Uri(this.navigation.BaseUri).AbsolutePath;
		}
	}
}
