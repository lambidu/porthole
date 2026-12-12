using Microsoft.AspNetCore.Components;
using Porthole.Engine.Definitions;
using Porthole.Engine.Expressions;
using Porthole.Engine.Layouts;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Display;

/// <summary>
/// One placement on the Display: its widget, drawn over the latest value of its output, at most once per refresh
/// interval.
/// </summary>
public sealed partial class PlacementView : ComponentBase, IDisposable {
	private readonly DefinitionStore store;
	private readonly ProviderHost host;
	private readonly ViewStateStore views;
	private readonly Lock gate = new Lock();
	private readonly WidgetContext context;
	private String? result;
	private DateTimeOffset resultUntil;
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
	/// <param name="views">
	/// Where the placement's pins are kept.
	/// </param>
	public PlacementView(DefinitionStore store, ProviderHost host, ViewStateStore views) {
		this.store = store;
		this.host = host;
		this.views = views;
		this.context = new WidgetContext(this) {
			Run = this.RunAction,
			PinsChanged = (pins) => {
				this.views.SavePins(this.ViewName, pins);
			},
		};
		this.views.Changed += this.OnViewChanged;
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
			return this.HasValue ? null : this.state?.Error;
		}
	}

	/// <summary>
	/// How the last action went, shown briefly under the widget, or null.
	/// </summary>
	public String? Result {
		get {
			return DateTimeOffset.UtcNow < this.resultUntil ? this.result : null;
		}
	}

	// Pins belong to a widget showing an output, so they stay when the placement moves on its layout.
	private String ViewName {
		get {
			return $"{this.Placement.Provider}.{this.Placement.Output}.{this.Placement.Widget}";
		}
	}

	private Boolean HasValue {
		get {
			return this.state?.Latest is not null || this.state?.Rows is not null;
		}
	}

	/// <summary>
	/// The widget drawn over the output's latest value, or null while there is none yet.
	/// </summary>
	public RenderFragment? Content {
		get {
			if (!this.HasValue) {
				return null;
			}
			var latest = this.state!.Latest;
			var widget = this.store.Widgets[this.Placement.Widget];
			var settings = widget.Params.ToDictionary((param) => {
				return param.Name;
			}, (param) => {
				return (Object?)this.Placement.Settings.GetValueOrDefault(param.Name, param.Default);
			});
			var scope = new Scope();
			scope.Values["value"] = latest?.Value;
			scope.Values["unit"] = latest?.Unit;
			scope.Values["max"] = latest?.Max;
			scope.Values["history"] = this.state.History.Select((metric) => {
				return (Object?)metric.Value;
			}).ToList();
			scope.Values["rows"] = this.state.Rows;
			scope.Values["settings"] = settings;
			// Read on every draw, so a pin changed on another Display shows here too.
			this.context.Restore(this.views.Pins(this.ViewName));
			return widget.Render(scope, this.context);
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this.views.Changed -= this.OnViewChanged;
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

	private async Task RunAction(ActionCall call, IReadOnlyDictionary<String, String> arguments, String key) {
		var declared = call.Provider == this.Placement.Provider
			? this.store.Providers.GetValueOrDefault(call.Provider)?.Actions.FirstOrDefault((action) => {
				return action.Name == call.Action;
			})
			: null;
		if (declared is null) {
			this.Show($"'{call.Provider}.{call.Action}' is not an action of '{this.Placement.Provider}'.");
			return;
		}
		if (!this.context.Tap(key, declared.Destructive, DateTimeOffset.UtcNow)) {
			// Redraws once the confirmation has run out, so the button shows its own content again.
			_ = Task.Delay(TimeSpan.FromSeconds(3.1)).ContinueWith((delay) => {
				return this.InvokeAsync(this.StateHasChanged);
			}, TaskScheduler.Default);
			return;
		}
		this.Show($"{call.Action}…");
		await this.InvokeAsync(this.StateHasChanged);
		try {
			await this.host.Run(call.Provider, call.Action, arguments);
			this.Show($"{call.Action}: done");
		} catch (InvalidOperationException error) {
			this.Show(error.Message);
		}
	}

	private void Show(String message) {
		this.result = message;
		this.resultUntil = DateTimeOffset.UtcNow.AddSeconds(4);
		_ = Task.Delay(TimeSpan.FromSeconds(4.1)).ContinueWith((delay) => {
			return this.InvokeAsync(this.StateHasChanged);
		}, TaskScheduler.Default);
	}

	private void OnViewChanged(String placement) {
		if (placement == this.ViewName) {
			_ = this.InvokeAsync(this.StateHasChanged);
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
