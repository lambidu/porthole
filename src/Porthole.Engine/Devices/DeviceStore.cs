using System.Xml.Linq;

namespace Porthole.Engine.Devices;

/// <summary>
/// The devices named in the Admin, kept in <c>devices.xml</c> in the data folder.
/// </summary>
public sealed class DeviceStore {
	private readonly String file;
	private readonly Lock gate = new Lock();
	private List<Device> devices;

	/// <summary>
	/// Creates the store and reads the file, if there is one.
	/// </summary>
	/// <param name="folder">
	/// The data folder.
	/// </param>
	public DeviceStore(String folder) {
		ArgumentNullException.ThrowIfNull(folder);

		this.file = Path.Combine(folder, "devices.xml");
		this.devices = !File.Exists(this.file) ? [] : [.. XDocument.Load(this.file).Root!.Elements("Device").Select((element) => {
			return new Device((String)element.Attribute("serial")!, (String)element.Attribute("name")!, (String?)element.Attribute("layout"));
		})];
	}

	/// <summary>
	/// Raised after a device is saved.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// The named devices, in the order they were first saved.
	/// </summary>
	public IReadOnlyList<Device> Devices {
		get {
			return this.devices;
		}
	}

	/// <summary>
	/// Adds a device, or replaces the one with its serial, and writes the file.
	/// </summary>
	/// <param name="device">
	/// The device.
	/// </param>
	public void Save(Device device) {
		ArgumentNullException.ThrowIfNull(device);

		lock (this.gate) {
			var devices = new List<Device>(this.devices);
			var index = devices.FindIndex((existing) => {
				return existing.Serial == device.Serial;
			});
			if (index < 0) {
				devices.Add(device);
			} else {
				devices[index] = device;
			}
			var document = new XDocument(new XElement("Devices", devices.Select((saved) => {
				return new XElement("Device",
					new XAttribute("serial", saved.Serial),
					new XAttribute("name", saved.Name),
					saved.Layout is null ? null : new XAttribute("layout", saved.Layout)
				);
			})));
			Directory.CreateDirectory(Path.GetDirectoryName(this.file)!);
			// A temporary file, then a rename, so a crash never leaves half a file behind.
			var temporary = this.file + ".tmp";
			document.Save(temporary);
			File.Move(temporary, this.file, true);
			this.devices = devices;
		}
		this.Changed?.Invoke();
	}
}
