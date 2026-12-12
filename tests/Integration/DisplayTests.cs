using System.Net;
using System.Text.RegularExpressions;

namespace Porthole.Tests.Integration;

/// <summary>
/// The Display drawing a layout from the data folder, as the device first receives it.
/// </summary>
public sealed class DisplayTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// The layout's grid fills the screen and each placement sits on its cells, counted from 1 as CSS grid lines are.
	/// </summary>
	[Fact]
	public async Task Display_Layout_DrawsPlacementsOnGrid() {
		this.Write("providers/answer.xml", $"""
			<Provider name="answer">
				<Output name="value" shape="Metric" />
				<Implementation type="file" interval="1s">
					<File path="{Path.Combine(this.folder, "answer.txt")}" />
					<Fill output="value"><Value>42</Value></Fill>
				</Implementation>
			</Provider>
			""");
		this.Write("widgets/number.xml", """<Widget name="number" accepts="Metric"><BuiText>{value}</BuiText></Widget>""");
		this.Write("layouts/main.xml", """
			<Layout name="main" columns="4" rows="3">
				<Placement widget="number" output="answer.value" x="1" y="0" w="2" h="3" />
			</Layout>
			""");

		var body = await this.Get();

		Assert.Contains("grid-template-columns: repeat(4, 1fr)", body);
		Assert.Contains("grid-template-rows: repeat(3, 1fr)", body);
		Assert.Contains("grid-column: 2 / span 2", body);
		Assert.Contains("grid-row: 1 / span 3", body);
		Assert.Contains("data-widget=\"number\"", body);
	}

	/// <summary>
	/// The layout links its theme's CSS with a version in the URL, and the Display serves it compiled.
	/// </summary>
	[Fact]
	public async Task Display_Layout_LinksItsCompiledTheme() {
		this.Write("themes/dark.scss", "$body-bg: #101418;");
		this.Write("layouts/main.xml", """<Layout name="main" columns="4" rows="3" theme="dark" />""");
		var settings = this.Settings();

		await using (var server = await Server.Start(settings)) {
			using (var client = new HttpClient()) {
				var body = await client.GetStringAsync(server.DisplayUrl);
				var link = Assert.Single(Regex.Matches(body, "href=\"(themes/dark\\.css\\?v=[0-9a-f]{8})\"")).Groups[1].Value;
				var css = await client.GetStringAsync(new Uri(server.DisplayUrl, link));

				Assert.Contains("--bs-body-bg: #101418", css);
			}
		}
	}

	/// <summary>
	/// The page carries the ID of the server run that drew it, and the Display answers that same ID, so a page can tell
	/// when the server behind it has restarted.
	/// </summary>
	[Fact]
	public async Task Display_Boot_MatchesThePage() {
		this.Write("layouts/main.xml", """<Layout name="main" columns="4" rows="3" />""");

		await using (var server = await Server.Start(this.Settings())) {
			using (var client = new HttpClient()) {
				var body = await client.GetStringAsync(server.DisplayUrl);
				var page = Assert.Single(Regex.Matches(body, "<meta name=\"porthole-boot\" content=\"([0-9a-f]{32})\"")).Groups[1].Value;
				var boot = await client.GetStringAsync(new Uri(server.DisplayUrl, "boot"));

				Assert.Equal(page, boot);
			}
		}
	}

	/// <summary>
	/// The page carries a sign, hidden while the server answers, that says the Display has lost it, so a frozen screen
	/// never passes for a live one.
	/// </summary>
	[Fact]
	public async Task Display_CarriesAHiddenNotConnectedSign() {
		var body = await this.Get();

		Assert.Contains("""<div id="porthole-offline" role="status" hidden>""", body);
		Assert.Contains("Not connected", body);
	}

	/// <summary>
	/// A placement whose widget is missing shows the error in its own cells.
	/// </summary>
	[Fact]
	public async Task Display_MissingWidget_ShowsErrorInPlacement() {
		this.Write("layouts/main.xml", """
			<Layout name="main" columns="4" rows="3">
				<Placement widget="gone" output="answer.value" x="0" y="0" w="1" h="1" />
			</Layout>
			""");

		var body = await this.Get();

		Assert.Contains("There is no widget named 'gone'.", body);
	}

	/// <summary>
	/// With no layout to show, the Display says which one it looked for.
	/// </summary>
	[Fact]
	public async Task Display_MissingLayout_SaysSo() {
		var body = await this.Get();

		Assert.Contains("There is no layout named 'main'.", body);
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private async Task<String> Get() {
		await using (var server = await Server.Start(this.Settings())) {
			using (var client = new HttpClient()) {
				return WebUtility.HtmlDecode(await client.GetStringAsync(server.DisplayUrl));
			}
		}
	}

	private Settings Settings() {
		return new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
			DataFolder = this.folder,
		};
	}

	private void Write(String relative, String content) {
		var path = Path.Combine(this.folder, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
