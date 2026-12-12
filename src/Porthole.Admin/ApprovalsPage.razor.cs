using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;

namespace Porthole.Admin;

/// <summary>
/// The Admin's approvals page: every provider that runs commands or takes actions and is waiting for the owner, with
/// everything it would run, and the ones already approved.
/// </summary>
public sealed partial class ApprovalsPage : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly ApprovalStore approvals;
	private String? message;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="store">
	/// The loaded providers.
	/// </param>
	/// <param name="approvals">
	/// What the owner has approved.
	/// </param>
	public ApprovalsPage(DefinitionStore store, ApprovalStore approvals) {
		this.store = store;
		this.approvals = approvals;
	}

	/// <summary>
	/// The providers waiting for approval, by name.
	/// </summary>
	public IReadOnlyList<Provider> Waiting {
		get {
			return [.. this.store.Providers.Values.Where((provider) => {
				return !this.approvals.Covers(provider);
			}).OrderBy((provider) => {
				return provider.Name;
			}, StringComparer.OrdinalIgnoreCase)];
		}
	}

	/// <summary>
	/// The providers that needed approval and have it, by name.
	/// </summary>
	public IReadOnlyList<Provider> Approved {
		get {
			return [.. this.store.Providers.Values.Where((provider) => {
				return provider.NeedsApproval && this.approvals.Covers(provider);
			}).OrderBy((provider) => {
				return provider.Name;
			}, StringComparer.OrdinalIgnoreCase)];
		}
	}

	/// <summary>
	/// How an implementation reads its data, in a line: the command it runs, the file it reads or the socket it asks.
	/// </summary>
	/// <param name="implementation">
	/// The implementation.
	/// </param>
	/// <returns>
	/// The line.
	/// </returns>
	public static String Reads(Implementation implementation) {
		ArgumentNullException.ThrowIfNull(implementation);

		return implementation.Type switch {
			ProviderType.Command => String.Join(" ", [implementation.Program, .. implementation.Arguments]),
			ProviderType.File => $"reading {implementation.Path}",
			_ => $"asking {implementation.Socket}",
		};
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

	private void Approve(Provider provider) {
		this.approvals.Approve(provider);
		this.message = $"Approved {provider.Name}. It runs wherever it is shown.";
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
