using Microsoft.AspNetCore.Components;

namespace Porthole.Display;

/// <summary>
/// The Display's HTML document, rendered once per page load, with its routes running interactively inside it.
/// </summary>
public sealed partial class DisplayApp : ComponentBase {
	private readonly NavigationManager navigation;

	/// <summary>
	/// Creates the document.
	/// </summary>
	/// <param name="navigation">
	/// The current address, which carries the base path the Display is served under.
	/// </param>
	public DisplayApp(NavigationManager navigation) {
		this.navigation = navigation;
	}

	/// <summary>
	/// The base path the Display is served under, ending in <c>/</c>, so Blazor's own requests stay under it.
	/// </summary>
	public String BaseHref {
		get {
			return new Uri(this.navigation.BaseUri).AbsolutePath;
		}
	}
}
