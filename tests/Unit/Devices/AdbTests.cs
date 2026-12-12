using Porthole.Engine.Devices;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Devices;

/// <summary>
/// The debug bridge, run against a stand-in <c>adb</c> that answers as the real one does.
/// </summary>
public sealed class AdbTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Every device adb lists is read with its serial, its state and its model, and a device that has not allowed USB
	/// debugging yet comes without a model.
	/// </summary>
	[Fact]
	public async Task List_ReadsSerialStateAndModel() {
		this.FakeAdb("""
			printf 'List of devices attached\nR58M12ABCDE            device usb:1-2 product:tab model:Tab_S_10 device:tab transport_id:3\nEMU0001                unauthorized usb:1-3 transport_id:4\n\n'
			""");

		var devices = await new Adb(new ToolPath([this.folder])).List();

		Assert.Equal([new ConnectedDevice("R58M12ABCDE", "device", "Tab S 10"), new ConnectedDevice("EMU0001", "unauthorized", "")], devices);
	}

	/// <summary>
	/// Reversing forwards the device's port 5090 to the PC's port, on that device alone.
	/// </summary>
	[Fact]
	public async Task Reverse_ForwardsTheDisplayPortOfThatDevice() {
		var called = Path.Combine(this.folder, "called");
		this.FakeAdb($"""
			echo "$@" > {called}
			""");

		await new Adb(new ToolPath([this.folder])).Reverse("R58M12ABCDE", 5100);

		Assert.Equal("-s R58M12ABCDE reverse tcp:5090 tcp:5100", File.ReadAllText(called).Trim());
	}

	/// <summary>
	/// Tracking reads every list adb sends, each a length in hex and a line per device, until adb ends it.
	/// </summary>
	[Fact]
	public async Task Track_ReadsEachListUntilAdbEnds() {
		this.FakeAdb("""
			printf '000fEMU0001\tdevice\n0000'
			""");
		var lists = new List<IReadOnlyList<ConnectedDevice>>();

		await foreach (var devices in new Adb(new ToolPath([this.folder])).Track(CancellationToken.None)) {
			lists.Add(devices);
		}

		Assert.Equal(2, lists.Count);
		Assert.Equal([new ConnectedDevice("EMU0001", "device", "")], lists[0]);
		Assert.Empty(lists[1]);
	}

	/// <summary>
	/// Without adb on the tool path the bridge says so instead of failing somewhere deeper.
	/// </summary>
	[Fact]
	public async Task List_WithoutAdb_SaysItIsMissing() {
		var adb = new Adb(new ToolPath([this.folder]));

		Assert.False(adb.Installed);
		var error = await Assert.ThrowsAsync<InvalidOperationException>(() => {
			return adb.List();
		});
		Assert.Contains("adb was not found", error.Message);
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private void FakeAdb(String script) {
		var path = Path.Combine(this.folder, "adb");
		File.WriteAllText(path, $"#!/bin/sh\n{script}\n");
		if (!OperatingSystem.IsWindows()) {
			File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
	}
}
