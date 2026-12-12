using System.Net;

namespace Porthole.Tests.Integration;

/// <summary>
/// The Admin editing the layout the Display shows.
/// </summary>
public sealed class AdminTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// The Admin frames a preview that draws the layout as the Display does, with a frame over each placement's cells
	/// to move and resize it by, beside a gallery of the installed widgets to drag onto it.
	/// </summary>
	[Fact]
	public async Task Admin_Layout_DrawsAFrameOverEachPlacement() {
		this.Write("widgets/number.xml", """<Widget name="number" accepts="Metric"><BuiText>{value}</BuiText></Widget>""");
		this.Write("layouts/main.xml", """
			<Layout name="main" columns="4" rows="3">
				<Placement widget="number" output="answer.value" x="1" y="0" w="2" h="3" />
			</Layout>
			""");
		var settings = new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
			DataFolder = this.folder,
		};

		await using (var server = await Server.Start(settings)) {
			using (var client = new HttpClient()) {
				var page = await client.GetStringAsync(server.AdminUrl);
				var body = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(server.AdminUrl, "preview")));

				Assert.Contains("<iframe class=\"admin-preview\" src=\"preview\"", page);
				Assert.Contains("draggable=\"true\" data-widget=\"number\"", page);

				Assert.Contains("grid-template-columns: repeat(4, 1fr)", body);
				Assert.Contains("data-widget=\"number\"", body);
				Assert.Contains("class=\"admin-frame\" data-index=\"0\" style=\"grid-column: 2 / span 2; grid-row: 1 / span 3\"", body);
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
