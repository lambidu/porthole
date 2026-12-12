using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Porthole.Display;
using Porthole.Engine.Definitions;
using Porthole.Engine.Devices;

namespace Porthole.Admin;

/// <summary>
/// The Admin's devices page: every device adb can see and every device named before, each forwarded to the Display
/// and named and given a layout here.
/// </summary>
public sealed partial class DevicesPage : ComponentBase, IDisposable {
	private readonly Adb adb;
	private readonly DeviceStore devices;
	private readonly DefinitionStore store;
	private readonly DisplayOptions options;
	private IReadOnlyList<ConnectedDevice> connected = [];
	private String? message;
	private String? editing;
	private String name = String.Empty;
	private String layout = String.Empty;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="adb">
	/// Finds the devices plugged in and forwards them to the Display.
	/// </param>
	/// <param name="devices">
	/// The devices named before.
	/// </param>
	/// <param name="store">
	/// The layouts a device can be given.
	/// </param>
	/// <param name="options">
	/// The port the Display listens on.
	/// </param>
	public DevicesPage(Adb adb, DeviceStore devices, DefinitionStore store, DisplayOptions options) {
		this.adb = adb;
		this.devices = devices;
		this.store = store;
		this.options = options;
	}

	/// <summary>
	/// Whether adb is being asked something, so the button waits for it.
	/// </summary>
	public Boolean Busy { get; private set; }

	/// <summary>
	/// The serial of the device whose name and layout are being edited, or null.
	/// </summary>
	public String? Editing {
		get {
			return this.editing;
		}
	}

	/// <summary>
	/// The line under the title: what the last connect did, why adb failed, or what the page is for.
	/// </summary>
	public String Status {
		get {
			if (!this.adb.Installed) {
				return "adb was not found. Install Android's platform tools and put adb on the PATH.";
			}
			return this.message ?? "Devices plugged in over USB, and the ones you have named.";
		}
	}

	/// <summary>
	/// The layouts a device can be given, by name.
	/// </summary>
	public IEnumerable<String> Layouts {
		get {
			return this.store.Layouts.Keys.Order(StringComparer.OrdinalIgnoreCase);
		}
	}

	/// <summary>
	/// The named devices in the order they were named, then the ones plugged in that have no name yet.
	/// </summary>
	public IReadOnlyList<Row> Rows {
		get {
			var named = this.devices.Devices.Select((device) => {
				var plugged = this.connected.FirstOrDefault((candidate) => {
					return candidate.Serial == device.Serial;
				});
				return new Row(device.Serial, device.Name, plugged?.Model ?? String.Empty, plugged?.State, device.Layout);
			});
			var unnamed = this.connected.Where((candidate) => {
				return !this.IsNamed(candidate.Serial);
			}).Select((candidate) => {
				return new Row(candidate.Serial, null, candidate.Model, candidate.State, null);
			});
			return [.. named, .. unnamed];
		}
	}

	/// <summary>
	/// Whether a device has been named.
	/// </summary>
	/// <param name="serial">
	/// The device's serial.
	/// </param>
	/// <returns>
	/// True when it is in <c>devices.xml</c>.
	/// </returns>
	public Boolean IsNamed(String serial) {
		return this.devices.Devices.Any((device) => {
			return device.Serial == serial;
		});
	}

	/// <summary>
	/// A device's model as adb last reported it.
	/// </summary>
	/// <param name="serial">
	/// The device's serial.
	/// </param>
	/// <returns>
	/// The model, or "Unknown model" when adb has not reported one.
	/// </returns>
	public String ModelOf(String serial) {
		var model = this.connected.FirstOrDefault((candidate) => {
			return candidate.Serial == serial;
		})?.Model;
		return String.IsNullOrEmpty(model) ? "Unknown model" : model;
	}

	/// <inheritdoc />
	public void Dispose() {
		this.devices.Changed -= this.Redraw;
	}

	/// <inheritdoc />
	protected override async Task OnInitializedAsync() {
		this.devices.Changed += this.Redraw;
		if (this.adb.Installed) {
			try {
				this.connected = await this.adb.List();
			} catch (InvalidOperationException failure) {
				this.message = failure.Message;
			}
		}
	}

	// Looks again for devices, forwards every one that is ready, and offers a name for the first one that has none.
	private async Task Connect() {
		this.Busy = true;
		await this.InvokeAsync(this.StateHasChanged);
		try {
			this.connected = await this.adb.List();
			var ready = this.connected.Where((device) => {
				return device.State == "device";
			}).ToList();
			foreach (var device in ready) {
				await this.adb.Reverse(device.Serial, this.options.Port);
			}
			var waiting = this.connected.Count - ready.Count;
			this.message = (ready.Count, waiting) switch {
				(0, 0) => "No device found. Plug one in over USB with USB debugging turned on.",
				(0, _) => "Allow USB debugging on the device, then press Connect device again.",
				(1, _) => "Connected 1 device. It shows the Display now.",
				_ => $"Connected {ready.Count} devices. They show the Display now.",
			};
			var unnamed = ready.FirstOrDefault((device) => {
				return !this.IsNamed(device.Serial);
			});
			if (unnamed is not null) {
				this.Edit(unnamed.Serial);
			}
		} catch (InvalidOperationException failure) {
			this.message = failure.Message;
		} finally {
			this.Busy = false;
			await this.InvokeAsync(this.StateHasChanged);
		}
	}

	private void Edit(String serial) {
		var device = this.devices.Devices.FirstOrDefault((candidate) => {
			return candidate.Serial == serial;
		});
		this.editing = serial;
		this.name = device?.Name ?? String.Empty;
		this.layout = device?.Layout ?? String.Empty;
	}

	private void OnRowKey(KeyboardEventArgs args, String serial) {
		if (args.Key is "Enter" or " ") {
			this.Edit(serial);
		}
	}

	private void Save() {
		if (this.editing is null || String.IsNullOrWhiteSpace(this.name)) {
			return;
		}
		this.devices.Save(new Device(this.editing, this.name.Trim(), this.layout.Length == 0 ? null : this.layout));
		this.message = $"Saved {this.name.Trim()}.";
		this.editing = null;
	}

	private void Cancel() {
		this.editing = null;
	}

	private void Redraw() {
		_ = this.InvokeAsync(this.StateHasChanged);
	}

	/// <summary>
	/// One line of the devices table.
	/// </summary>
	/// <param name="Serial">
	/// The serial adb knows it by.
	/// </param>
	/// <param name="Name">
	/// Its name, or null when it has none yet.
	/// </param>
	/// <param name="Model">
	/// Its model, or an empty string when it is not plugged in or not allowed yet.
	/// </param>
	/// <param name="State">
	/// What adb says of it, or null when it is not plugged in.
	/// </param>
	/// <param name="Layout">
	/// The layout it was given, or null for the active one.
	/// </param>
	public sealed record Row(String Serial, String? Name, String Model, String? State, String? Layout);
}
