using System.Diagnostics;
using System.Net;

namespace Porthole.Tests.Integration;

/// <summary>
/// The Admin's definitions page, where a new definition is tried out live.
/// </summary>
public sealed class DefinitionsTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Every loaded provider, widget and layout is listed, and a file that did not load is named with why. A
	/// provider's whole row opens it.
	/// </summary>
	[Fact]
	public async Task Definitions_ListsEveryDefinitionAndEveryError() {
		this.WriteDefinitions();
		this.Write("widgets/broken.xml", "<Widget name=");

		await using (var server = await this.Start()) {
			using (var client = new HttpClient()) {
				var body = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(server.AdminUrl, "definitions")));

				Assert.Contains("answer", body);
				Assert.Contains("number", body);
				Assert.Contains("main", body);
				Assert.Contains("broken.xml", body);
				Assert.Contains("""<div role="row" class="aw-table-row aw-table-clickable" tabindex="0">""", body);
			}
		}
	}

	/// <summary>
	/// A provider's page runs it and shows each output's value beside the text it was read from.
	/// </summary>
	[Fact]
	public async Task Provider_ShowsValueAndRawData() {
		this.WriteDefinitions();

		await using (var server = await this.Start()) {
			using (var client = new HttpClient()) {
				var body = String.Empty;
				var clock = Stopwatch.StartNew();
				while (!body.Contains("answer=42", StringComparison.Ordinal) && clock.Elapsed < TimeSpan.FromSeconds(10)) {
					body = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(server.AdminUrl, "definitions/providers/answer")));
				}

				Assert.Contains("answer=42", body);
				Assert.Contains("Fresh", body);
				Assert.Contains(">42<", body);
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private async Task<Server> Start() {
		return await Server.Start(new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
			DataFolder = this.folder,
		});
	}

	private void WriteDefinitions() {
		this.Write("answer.txt", "answer=42");
		this.Write("providers/answer.xml", $"""
			<Provider name="answer">
				<Output name="value" shape="Metric" unit="" />
				<Implementation type="file" interval="1s">
					<File path="{Path.Combine(this.folder, "answer.txt")}" />
					<Fill output="value"><Regex pattern="answer=(?&lt;n&gt;\d+)" /><Value>n</Value></Fill>
				</Implementation>
			</Provider>
			""");
		this.Write("widgets/number.xml", """<Widget name="number" accepts="Metric"><BuiText>{value}</BuiText></Widget>""");
		this.Write("layouts/main.xml", """
			<Layout name="main" columns="4" rows="3">
				<Placement widget="number" output="answer.value" x="0" y="0" w="2" h="1" />
			</Layout>
			""");
	}

	private void Write(String relative, String content) {
		var path = Path.Combine(this.folder, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
