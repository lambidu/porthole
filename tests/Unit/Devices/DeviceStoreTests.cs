using Porthole.Engine.Devices;

namespace Porthole.Tests.Unit.Devices;

/// <summary>
/// The named devices, kept in <c>devices.xml</c> so they outlive the server.
/// </summary>
public sealed class DeviceStoreTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// A saved device is read back by a store started later on the same folder, layout and all.
	/// </summary>
	[Fact]
	public void Save_IsReadByALaterStore() {
		new DeviceStore(this.folder).Save(new Device("R58M12ABCDE", "Kitchen", "night"));

		Assert.Equal([new Device("R58M12ABCDE", "Kitchen", "night")], new DeviceStore(this.folder).Devices);
	}

	/// <summary>
	/// Saving a device with a known serial renames it in place rather than adding a second one, and says so.
	/// </summary>
	[Fact]
	public void Save_KnownSerial_ReplacesIt() {
		var store = new DeviceStore(this.folder);
		store.Save(new Device("R58M12ABCDE", "Kitchen", null));
		store.Save(new Device("EMU0001", "Desk", null));
		var changes = 0;
		store.Changed += () => {
			changes++;
		};

		store.Save(new Device("R58M12ABCDE", "Hallway", null));

		Assert.Equal([new Device("R58M12ABCDE", "Hallway", null), new Device("EMU0001", "Desk", null)], new DeviceStore(this.folder).Devices);
		Assert.Equal(1, changes);
	}

	/// <summary>
	/// With no file yet there are no named devices.
	/// </summary>
	[Fact]
	public void Devices_NoFile_IsEmpty() {
		Assert.Empty(new DeviceStore(this.folder).Devices);
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}
}
