using System.Diagnostics;
using Porthole.Engine.Devices;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Devices;

/// <summary>
/// The adb watcher, which keeps every device forwarded to the Display without anyone pressing a button.
/// </summary>
public sealed class AdbWatcherTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// A device is forwarded when it appears and again each time it comes back, as after a USB reset, which drops
	/// adb's forwarding. A device that has not allowed USB debugging is left alone.
	/// </summary>
	[Fact]
	public async Task Run_ForwardsEachDeviceEachTimeItAppears() {
		var called = Path.Combine(this.folder, "called");
		var path = Path.Combine(this.folder, "adb");
		File.WriteAllText(path, $"""
			#!/bin/sh
			if [ "$1" = "track-devices" ]; then
				printf '000fEMU0001\tdevice\n'
				sleep 0.2
				printf '0000'
				sleep 0.2
				printf '0028EMU0001\tdevice\nR58M12ABCDE\tunauthorized\n'
				sleep 30
			else
				echo "$@" >> {called}
			fi

			""");
		if (!OperatingSystem.IsWindows()) {
			File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
		var watcher = new AdbWatcher(new Adb(new ToolPath([this.folder])), 5100);

		using (var cancellation = new CancellationTokenSource()) {
			var running = watcher.Run(cancellation.Token);
			var clock = Stopwatch.StartNew();
			while ((!File.Exists(called) || File.ReadAllLines(called).Length < 2) && clock.Elapsed < TimeSpan.FromSeconds(5)) {
				await Task.Delay(50);
			}
			await Task.Delay(300);
			await cancellation.CancelAsync();
			await running;
		}

		Assert.Equal(["-s EMU0001 reverse tcp:5090 tcp:5100", "-s EMU0001 reverse tcp:5090 tcp:5100"], File.ReadAllLines(called));
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}
}
