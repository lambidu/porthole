using System.Net;

namespace Porthole.Tests.Integration;

/// <summary>
/// The Admin's devices page.
/// </summary>
public sealed class DevicesTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// The devices named in <c>devices.xml</c> are listed with their serial and layout, under a button to connect
	/// another. A click anywhere on a row opens its device, and the row's menu offers the same first.
	/// </summary>
	[Fact]
	public async Task Devices_ListsTheNamedOnes() {
		File.WriteAllText(Path.Combine(this.folder, "devices.xml"), """<Devices><Device serial="R58M12ABCDE" name="Kitchen" layout="night" /></Devices>""");
		var settings = new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
			DataFolder = this.folder,
		};

		await using (var server = await Server.Start(settings)) {
			using (var client = new HttpClient()) {
				var body = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(server.AdminUrl, "devices")));

				Assert.Contains("Kitchen", body);
				Assert.Contains("R58M12ABCDE", body);
				Assert.Contains("night", body);
				Assert.Contains("Connect device", body);
				Assert.Contains("""<div role="row" class="aw-table-row aw-table-clickable" tabindex="0">""", body);
				Assert.Contains("bi-three-dots-vertical", body);
				Assert.Contains("Edit device", body);
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}
}
