using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Providers;

/// <summary>
/// The provider host: running a provider only while something shows one of its outputs, and following edits to
/// its definition.
/// </summary>
public sealed class ProviderHostTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Subscribing to an output starts its provider, and its values arrive.
	/// </summary>
	[Fact]
	public async Task Subscribe_StartsProvider() {
		this.WriteProvider("7");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			await using (var host = new ProviderHost(store, new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var received = new TaskCompletionSource<OutputState>();

				using (host.Subscribe("echo", "value", (state) => {
					if (state.Latest is not null) {
						received.TrySetResult(state);
					}
				})) {
					var state = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));

					Assert.Equal(7.0, state.Latest!.Value);
					Assert.True(host.IsRunning("echo"));
				}
			}
		}
	}

	/// <summary>
	/// A provider nothing shows does not run, so an unused provider costs the PC nothing.
	/// </summary>
	[Fact]
	public async Task Unsubscribe_Last_StopsProvider() {
		this.WriteProvider("7");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			await using (var host = new ProviderHost(store, new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				Assert.False(host.IsRunning("echo"));

				var subscription = host.Subscribe("echo", "value", (state) => {
				});
				subscription.Dispose();

				Assert.False(host.IsRunning("echo"));
			}
		}
	}

	/// <summary>
	/// Editing a running provider's file restarts it with the new definition, and subscribers get its new values
	/// without subscribing again.
	/// </summary>
	[Fact]
	public async Task DefinitionChange_RestartsRunningProvider() {
		this.WriteProvider("7");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			store.Watch();
			await using (var host = new ProviderHost(store, new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var eight = new TaskCompletionSource<OutputState>();
				using (host.Subscribe("echo", "value", (state) => {
					if (state.Latest?.Value == 8.0) {
						eight.TrySetResult(state);
					}
				})) {
					this.WriteProvider("8");

					await eight.Task.WaitAsync(TimeSpan.FromSeconds(5));
				}
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private void WriteProvider(String number) {
		Directory.CreateDirectory(Path.Combine(this.folder, "providers"));
		File.WriteAllText(Path.Combine(this.folder, "providers", "echo.xml"), $"""
			<Provider name="echo">
				<Output name="value" shape="Metric" />
				<Implementation type="command" interval="100ms"><Command program="echo"><Arg>{number}</Arg></Command><Fill output="value"><Csv /><Value>csv[0]</Value></Fill></Implementation>
			</Provider>
			""");
	}
}
