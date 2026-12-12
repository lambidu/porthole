namespace Porthole.Engine.Devices;

/// <summary>
/// Forwards every device adb sees to the Display as it appears, so a device that was unplugged, reset or restarted
/// shows the Display again by itself.
/// </summary>
public sealed class AdbWatcher {
	private static readonly TimeSpan Retry = TimeSpan.FromSeconds(5);

	private readonly Adb adb;
	private readonly Int32 port;

	/// <summary>
	/// Creates a watcher.
	/// </summary>
	/// <param name="adb">
	/// The debug bridge to watch and forward through.
	/// </param>
	/// <param name="port">
	/// The PC's port the Display listens on.
	/// </param>
	public AdbWatcher(Adb adb, Int32 port) {
		ArgumentNullException.ThrowIfNull(adb);

		this.adb = adb;
		this.port = port;
	}

	/// <summary>
	/// Watches until cancelled.
	/// </summary>
	/// <param name="cancellation">
	/// Stops watching.
	/// </param>
	/// <returns>
	/// A task that ends when watching stops.
	/// </returns>
	public async Task Run(CancellationToken cancellation) {
		try {
			while (true) {
				if (this.adb.Installed) {
					// Forwarding lives in adb's server and on the device, so a device that leaves the list, or a server
					// that restarts and ends tracking, loses it: either way the device is forwarded again when it is back.
					var forwarded = new HashSet<String>();
					try {
						await foreach (var devices in this.adb.Track(cancellation).ConfigureAwait(false)) {
							var ready = devices.Where((device) => {
								return device.State == "device";
							}).Select((device) => {
								return device.Serial;
							}).ToList();
							forwarded.IntersectWith(ready);
							foreach (var serial in ready.Where((serial) => {
								return !forwarded.Contains(serial);
							})) {
								// A device that has just appeared can refuse for a moment while it finishes coming up.
								for (var attempt = 0; attempt < 5 && !forwarded.Contains(serial); attempt++) {
									try {
										await this.adb.Reverse(serial, this.port).ConfigureAwait(false);
										forwarded.Add(serial);
									} catch (InvalidOperationException) {
										await Task.Delay(TimeSpan.FromSeconds(1), cancellation).ConfigureAwait(false);
									}
								}
							}
						}
					} catch (InvalidOperationException) {
					}
				}
				await Task.Delay(AdbWatcher.Retry, cancellation).ConfigureAwait(false);
			}
		} catch (OperationCanceledException) {
			return;
		}
	}
}
