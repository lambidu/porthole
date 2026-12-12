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
			await using (var host = new ProviderHost(store, this.ApproveAll(store), new ToolPath(["/usr/bin", "/bin"]), "linux")) {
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
			await using (var host = new ProviderHost(store, this.ApproveAll(store), new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				Assert.False(host.IsRunning("echo"));

				var subscription = host.Subscribe("echo", "value", (state) => {
				});
				subscription.Dispose();

				Assert.False(host.IsRunning("echo"));
			}
		}
	}

	/// <summary>
	/// Editing a running provider's file stops it until the new version is approved, and then subscribers get its new
	/// values without subscribing again.
	/// </summary>
	[Fact]
	public async Task DefinitionChange_StopsUntilApprovedAgain() {
		this.WriteProvider("7");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			store.Watch();
			var approvals = this.ApproveAll(store);
			await using (var host = new ProviderHost(store, approvals, new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var seven = new TaskCompletionSource();
				var waiting = new TaskCompletionSource();
				var eight = new TaskCompletionSource();
				using (host.Subscribe("echo", "value", (state) => {
					if (state.Latest?.Value == 7.0) {
						seven.TrySetResult();
					}
					if (state.Error == ProviderHost.Unapproved) {
						waiting.TrySetResult();
					}
					if (state.Latest?.Value == 8.0) {
						eight.TrySetResult();
					}
				})) {
					await seven.Task.WaitAsync(TimeSpan.FromSeconds(5));
					this.WriteProvider("8");
					await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));

					Assert.False(host.IsRunning("echo"));
					approvals.Approve(store.Providers["echo"]);
					await eight.Task.WaitAsync(TimeSpan.FromSeconds(5));
				}
			}
		}
	}

	/// <summary>
	/// A provider that runs a command does not run before it is approved, and says why to whoever shows it.
	/// Approving it starts it.
	/// </summary>
	[Fact]
	public async Task Subscribe_Unapproved_WaitsForApproval() {
		this.WriteProvider("7");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			var approvals = new ApprovalStore(this.folder);
			await using (var host = new ProviderHost(store, approvals, new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var latest = default(OutputState);
				var seven = new TaskCompletionSource();
				using (host.Subscribe("echo", "value", (state) => {
					latest = state;
					if (state.Latest?.Value == 7.0) {
						seven.TrySetResult();
					}
				})) {
					Assert.False(host.IsRunning("echo"));
					Assert.Equal(ProviderHost.Unapproved, latest?.Error);
					await Assert.ThrowsAsync<InvalidOperationException>(() => {
						return host.Run("echo", "anything", new Dictionary<String, String>());
					});

					approvals.Approve(store.Providers["echo"]);

					await seven.Task.WaitAsync(TimeSpan.FromSeconds(5));
				}
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	/// <summary>
	/// An action runs on a running provider, which fetches again at once so the Display shows its effect.
	/// </summary>
	[Fact]
	public async Task Run_Action_RunsAndFetchesAgain() {
		var marker = Path.Combine(this.folder, "touched");
		Directory.CreateDirectory(Path.Combine(this.folder, "providers"));
		File.WriteAllText(Path.Combine(this.folder, "providers", "files.xml"), $$"""
			<Provider name="files">
				<Output name="count" shape="Metric" />
				<Actions><Action name="touch" params="name" /></Actions>
				<Implementation type="command" interval="1h">
					<Command program="ls"><Arg>{{this.folder}}</Arg></Command>
					<Fill output="count"><Regex pattern="(?&lt;found&gt;touched)" /><Value>1</Value></Fill>
					<Run action="touch" program="touch"><Arg>{{this.folder}}/{name}</Arg></Run>
				</Implementation>
			</Provider>
			""");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			await using (var host = new ProviderHost(store, this.ApproveAll(store), new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var latest = default(OutputState);
				using (host.Subscribe("files", "count", (state) => {
					latest = state;
				})) {
					await host.Run("files", "touch", new Dictionary<String, String> { ["name"] = "touched" });

					Assert.True(File.Exists(marker));
					Assert.Equal(1.0, latest?.Latest?.Value);
				}
			}
		}
	}

	/// <summary>
	/// A fetch that began before an action and ends after the fetch the action asked for does not overwrite it, so
	/// the Display never falls back to how things were before the tap.
	/// </summary>
	[Fact]
	public async Task Run_Action_IsNotOverwrittenByAnEarlierFetch() {
		Directory.CreateDirectory(Path.Combine(this.folder, "providers"));
		File.WriteAllText(Path.Combine(this.folder, "providers", "files.xml"), $$"""
			<Provider name="files">
				<Output name="count" shape="Metric" />
				<Actions><Action name="touch" params="name" /></Actions>
				<Implementation type="command" interval="1h">
					<Command program="sh"><Arg>-c</Arg><Arg>ls {{this.folder}}; [ -e {{this.folder}}/touched ] || sleep 0.5</Arg></Command>
					<Fill output="count"><Regex pattern="(?&lt;found&gt;touched)" /><Value>1</Value></Fill>
					<Run action="touch" program="touch"><Arg>{{this.folder}}/{name}</Arg></Run>
				</Implementation>
			</Provider>
			""");
		using (var store = new DefinitionStore(this.folder, new KitRegistry([]))) {
			store.Load();
			await using (var host = new ProviderHost(store, this.ApproveAll(store), new ToolPath(["/usr/bin", "/bin"]), "linux")) {
				var latest = default(OutputState);
				using (host.Subscribe("files", "count", (state) => {
					latest = state;
				})) {
					await Task.Delay(100);
					await host.Run("files", "touch", new Dictionary<String, String> { ["name"] = "touched" });
					await Task.Delay(700);

					Assert.Equal(1.0, latest?.Latest?.Value);
					Assert.Null(latest?.Error);
				}
			}
		}
	}

	private ApprovalStore ApproveAll(DefinitionStore store) {
		var approvals = new ApprovalStore(this.folder);
		foreach (var provider in store.Providers.Values) {
			approvals.Approve(provider);
		}
		return approvals;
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
