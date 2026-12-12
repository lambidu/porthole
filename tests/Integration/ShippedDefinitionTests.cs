using Blazorify.Bootstrap;
using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Integration;

/// <summary>
/// The definitions Porthole ships in its data folder, read and run on this machine.
/// </summary>
public sealed class ShippedDefinitionTests {
	private static readonly String DataFolder = Path.Combine(AppContext.BaseDirectory, "data");
	private static readonly KitRegistry Kit = new KitRegistry([typeof(BuiCard).Assembly]);

	/// <summary>
	/// Every shipped definition loads without an error.
	/// </summary>
	[Fact]
	public void Load_ShippedDefinitions_HaveNoErrors() {
		using var store = new DefinitionStore(ShippedDefinitionTests.DataFolder, ShippedDefinitionTests.Kit);

		store.Load();

		Assert.Empty(store.Errors);
		Assert.Equal(["cpu", "docker", "gpu", "load", "memory"], store.Providers.Keys.Order());
		Assert.Equal(["container-groups", "metric"], store.Widgets.Keys.Order());
		Assert.Equal(["main"], store.Layouts.Keys);
	}

	/// <summary>
	/// The definitions Porthole ships come approved: every shipped provider that runs a command or takes an action is
	/// approved, at its current content, by the shipped <c>approvals.xml</c>.
	/// </summary>
	[Fact]
	public void Approvals_CoverEveryShippedProvider() {
		using var store = new DefinitionStore(ShippedDefinitionTests.DataFolder, ShippedDefinitionTests.Kit);
		store.Load();
		var approvals = new ApprovalStore(ShippedDefinitionTests.DataFolder);

		Assert.All(store.Providers.Values, (provider) => {
			Assert.True(approvals.Covers(provider), $"{provider.Name} is not approved at its current content.");
		});
	}

	/// <summary>
	/// The Linux system providers read real values from <c>/proc</c>, each within its range.
	/// </summary>
	[Theory]
	[InlineData("cpu", "total")]
	[InlineData("memory", "used")]
	[InlineData("load", "one")]
	[InlineData("load", "five")]
	[InlineData("load", "fifteen")]
	public async Task Fetch_LinuxProvider_ReportsValueInRange(String provider, String output) {
		using var store = new DefinitionStore(ShippedDefinitionTests.DataFolder, ShippedDefinitionTests.Kit);
		store.Load();
		var runner = new Runner(store.Providers[provider], ToolPath.FromEnvironment([]), "linux");
		var start = DateTimeOffset.Now;

		await runner.Fetch(start);
		await Task.Delay(200);
		await runner.Fetch(start.AddMilliseconds(200));

		var state = runner.Outputs[output];
		Assert.Equal(Freshness.Fresh, state.Freshness);
		Assert.InRange(state.Latest!.Value, 0.0, state.Latest.Max ?? Double.MaxValue);
	}
}
