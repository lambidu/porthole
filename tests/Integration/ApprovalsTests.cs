using System.Net;

namespace Porthole.Tests.Integration;

/// <summary>
/// The Admin's approvals page, where the owner reads what a provider would run before letting it.
/// </summary>
public sealed class ApprovalsTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// A provider waiting for approval is listed with every command it runs and every action it can take, each with
	/// what that action runs, beside the button that approves it. A provider that only reads is not listed.
	/// </summary>
	[Fact]
	public async Task Approvals_ListsEveryCommandAndActionOfEachWaitingProvider() {
		this.Write("providers/files.xml", """
			<Provider name="files">
				<Output name="count" shape="Metric" />
				<Actions><Action name="clear" params="name" destructive="true" /></Actions>
				<Implementation type="command" interval="5s">
					<Command program="ls"><Arg>-1</Arg><Arg>/srv/inbox</Arg></Command>
					<Fill output="count"><Value>1</Value></Fill>
					<Run action="clear" program="rm"><Arg>/srv/inbox/{name}</Arg></Run>
				</Implementation>
			</Provider>
			""");
		this.Write("providers/cpu.xml", """
			<Provider name="cpu">
				<Output name="total" shape="Metric" />
				<Implementation type="file" interval="2s"><File path="/proc/stat" /><Fill output="total"><Value>1</Value></Fill></Implementation>
			</Provider>
			""");

		await using (var server = await Server.Start(new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
			DataFolder = this.folder,
		})) {
			using (var client = new HttpClient()) {
				var body = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(server.AdminUrl, "approvals")));

				Assert.Contains("files", body);
				Assert.Contains("providers/files.xml", body);
				Assert.Contains("ls -1 /srv/inbox", body);
				Assert.Contains("clear", body);
				Assert.Contains("rm /srv/inbox/{name}", body);
				Assert.Contains("Approve files", body);
				Assert.DoesNotContain("/proc/stat", body);
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private void Write(String relative, String content) {
		var path = Path.Combine(this.folder, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
