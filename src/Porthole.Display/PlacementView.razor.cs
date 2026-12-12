using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Expressions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Providers;

namespace Porthole.Display;

/// <summary>
/// One placement on the Display: its widget, drawn over the latest value of its output, at most once per refresh
/// interval.
/// </summary>
public sealed partial class PlacementView : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly ProviderHost host;
	private readonly Lock gate = new Lock();
	private IDisposable? subscription;
	private (String Provider, String Output)? subscribed;
	private OutputState? state;
	private DateTimeOffset drawn = DateTimeOffset.MinValue;
	private Timer? due;

	/// <summary>
	/// Creates the placement.
	/// </summary>
	/// <param name="store">
	/// Where the widget comes from.
	/// </param>
	/// <param name="host">
	/// Where the output's values come from.
	/// </param>
	public PlacementView(DefinitionStore store, ProviderHost host) {
		this.store = store;
		this.host = host;
	}

	/// <summary>
	/// The placement to draw.
	/// </summary>
	[Parameter]
	[EditorRequired]
	public Placement Placement { get; set; } = null!;

	/// <summary>
	/// The least time between two draws; changes in between are drawn together at its end.
	/// </summary>
	[Parameter]
	public TimeSpan Refresh { get; set; } = TimeSpan.FromSeconds(2);

	/// <summary>
	/// The output's state, as a <c>data-state</c> the theme can style: waiting, fresh or stale.
	/// </summary>
	public String State {
		get {
			return (this.state?.Freshness ?? Freshness.Waiting).ToString().ToLowerInvariant();
		}
	}

	/// <summary>
	/// What stops the placement from being drawn, or null.
	/// </summary>
	public String? Problem {
		get {
			if (!this.store.Widgets.TryGetValue(this.Placement.Widget, out var widget)) {
				return $"There is no widget named '{this.Placement.Widget}'.";
			}
			var output = this.store.Providers.GetValueOrDefault(this.Placement.Provider)?.Outputs.FirstOrDefault((candidate) => {
				return candidate.Name == this.Placement.Output;
			});
			if (output is null) {
				return $"There is no output named '{this.Placement.Provider}.{this.Placement.Output}'.";
			}
			if (output.Shape != widget.Accepts) {
				return $"'{widget.Name}' shows a {widget.Accepts}, and '{this.Placement.Provider}.{this.Placement.Output}' is a {output.Shape}.";
			}
			return this.state?.Latest is null ? this.state?.Error : null;
		}
	}

	/// <summary>
	/// The widget drawn over the output's latest value, or null while there is none yet.
	/// </summary>
	public RenderFragment? Content {
		get {
			var latest = this.state?.Latest;
			if (latest is null) {
				return null;
			}
			var widget = this.store.Widgets[this.Placement.Widget];
			var settings = widget.Params.ToDictionary((param) => {
				return param.Name;
			}, (param) => {
				return (Object?)this.Placement.Settings.GetValueOrDefault(param.Name, param.Default);
			});
			var scope = new Scope();
			scope.Values["value"] = latest.Value;
			scope.Values["unit"] = latest.Unit;
			scope.Values["max"] = latest.Max;
			scope.Values["history"] = this.state!.History.Select((metric) => {
				return (Object?)metric.Value;
			}).ToList();
			scope.Values["settings"] = settings;
			return widget.Render(scope);
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this.subscription?.Dispose();
		lock (this.gate) {
			this.due?.Dispose();
			this.due = null;
		}
	}

	/// <inheritdoc />
	protected override void OnParametersSet() {
		var wanted = (this.Placement.Provider, this.Placement.Output);
		if (this.subscribed == wanted) {
			return;
		}
		this.subscription?.Dispose();
		this.state = null;
		this.subscribed = wanted;
		this.subscription = this.host.Subscribe(wanted.Provider, wanted.Output, this.OnChanged);
	}

	/// <inheritdoc />
	protected override void OnAfterRender(Boolean firstRender) {
		lock (this.gate) {
			this.drawn = DateTimeOffset.UtcNow;
		}
	}

	private void OnChanged(OutputState changed) {
		lock (this.gate) {
			this.state = changed;
			if (this.due is not null) {
				return;
			}
			var wait = this.drawn + this.Refresh - DateTimeOffset.UtcNow;
			if (wait > TimeSpan.Zero) {
				this.due = new Timer((timer) => {
					lock (this.gate) {
						this.due?.Dispose();
						this.due = null;
					}
					_ = this.InvokeAsync(this.StateHasChanged);
				}, null, wait, Timeout.InfiniteTimeSpan);
				return;
			}
		}
		_ = this.InvokeAsync(this.StateHasChanged);
	}
}
