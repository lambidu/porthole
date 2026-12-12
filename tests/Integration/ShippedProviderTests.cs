using Blazorify.Bootstrap;
using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Integration;

/// <summary>
/// The provider definitions Porthole ships in its data folder, read and run on this machine.
/// </summary>
public sealed class ShippedProviderTests {
	private static readonly String DataFolder = Path.Combine(AppContext.BaseDirectory, "data");
	private static readonly KitRegistry Kit = new KitRegistry([typeof(BuiCard).Assembly]);

	/// <summary>
	/// Every shipped definition loads without an error.
	/// </summary>
	[Fact]
	public void Load_ShippedProviders_HaveNoErrors() {
		using var store = new DefinitionStore(ShippedProviderTests.DataFolder, ShippedProviderTests.Kit);

		store.Load();

		Assert.Empty(store.Errors);
		Assert.Equal(["cpu", "gpu", "load", "memory"], store.Providers.Keys.Order());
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
		using var store = new DefinitionStore(ShippedProviderTests.DataFolder, ShippedProviderTests.Kit);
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
