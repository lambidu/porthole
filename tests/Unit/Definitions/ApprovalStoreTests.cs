using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Definitions;

/// <summary>
/// The owner's approvals, kept in <c>approvals.xml</c>, each tied to one version of one provider file.
/// </summary>
public sealed class ApprovalStoreTests : IDisposable {
	private const String Gpu = """
		<Provider name="gpu">
			<Output name="load" shape="Metric" />
			<Implementation type="command" interval="2s"><Command program="nvidia-smi" /><Fill output="load"><Value>1</Value></Fill></Implementation>
		</Provider>
		""";

	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// An approved provider stays approved after a restart, and an edit to it needs approving again.
	/// </summary>
	[Fact]
	public void Approve_LastsAcrossRestartsButNotEdits() {
		var provider = Provider.Parse(ApprovalStoreTests.Gpu, "gpu.xml");
		var changed = 0;
		var approvals = new ApprovalStore(this.folder);
		approvals.Changed += () => {
			changed++;
		};

		Assert.False(approvals.Covers(provider));
		approvals.Approve(provider);

		Assert.Equal(1, changed);
		Assert.True(new ApprovalStore(this.folder).Covers(provider));
		Assert.False(new ApprovalStore(this.folder).Covers(Provider.Parse(ApprovalStoreTests.Gpu.Replace("2s", "5s", StringComparison.Ordinal), "gpu.xml")));
		Assert.Contains("""<Approval file="providers/gpu.xml" hash=""", File.ReadAllText(Path.Combine(this.folder, "approvals.xml")));
	}

	/// <summary>
	/// A provider that only reads needs no approval.
	/// </summary>
	[Fact]
	public void Covers_ReadOnlyProvider_WithoutApproval() {
		var provider = Provider.Parse("""
			<Provider name="cpu">
				<Output name="total" shape="Metric" />
				<Implementation type="file" interval="2s"><File path="/proc/stat" /><Fill output="total"><Value>1</Value></Fill></Implementation>
			</Provider>
			""", "cpu.xml");

		Assert.True(new ApprovalStore(this.folder).Covers(provider));
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}
}
