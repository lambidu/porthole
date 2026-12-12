using System.Xml.Linq;
using Porthole.Engine.Providers;

namespace Porthole.Engine.Definitions;

/// <summary>
/// The owner's approvals of providers that run commands or take actions, kept in <c>approvals.xml</c> in the data
/// folder. Each names a provider file and the hash of the content that was approved, so an edit needs approving again.
/// </summary>
public sealed class ApprovalStore {
	private readonly String file;
	private readonly Lock gate = new Lock();
	private Dictionary<String, String> approved;

	/// <summary>
	/// Creates the store and reads the file, if there is one.
	/// </summary>
	/// <param name="folder">
	/// The data folder.
	/// </param>
	public ApprovalStore(String folder) {
		ArgumentNullException.ThrowIfNull(folder);

		this.file = Path.Combine(folder, "approvals.xml");
		this.approved = !File.Exists(this.file) ? [] : XDocument.Load(this.file).Root!.Elements("Approval").ToDictionary((element) => {
			return (String)element.Attribute("file")!;
		}, (element) => {
			return (String)element.Attribute("hash")!;
		});
	}

	/// <summary>
	/// Raised after a provider is approved.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// Whether a provider may run: it only reads, or this version of it was approved.
	/// </summary>
	/// <param name="provider">
	/// The provider as it was loaded.
	/// </param>
	/// <returns>
	/// True when it may run.
	/// </returns>
	public Boolean Covers(Provider provider) {
		ArgumentNullException.ThrowIfNull(provider);

		return !provider.NeedsApproval || this.approved.GetValueOrDefault(ApprovalStore.Key(provider)) == provider.Hash;
	}

	/// <summary>
	/// Approves a provider as it is now, replacing any approval of an earlier version, and writes the file.
	/// </summary>
	/// <param name="provider">
	/// The provider as it was loaded.
	/// </param>
	public void Approve(Provider provider) {
		ArgumentNullException.ThrowIfNull(provider);

		lock (this.gate) {
			var approved = new Dictionary<String, String>(this.approved) {
				[ApprovalStore.Key(provider)] = provider.Hash,
			};
			var document = new XDocument(new XElement("Approvals", approved.OrderBy((pair) => {
				return pair.Key;
			}, StringComparer.Ordinal).Select((pair) => {
				return new XElement("Approval", new XAttribute("file", pair.Key), new XAttribute("hash", pair.Value));
			})));
			Directory.CreateDirectory(Path.GetDirectoryName(this.file)!);
			// A temporary file, then a rename, so a crash never leaves half a file behind.
			var temporary = this.file + ".tmp";
			document.Save(temporary);
			File.Move(temporary, this.file, true);
			this.approved = approved;
		}
		this.Changed?.Invoke();
	}

	private static String Key(Provider provider) {
		return $"providers/{provider.File}";
	}
}
