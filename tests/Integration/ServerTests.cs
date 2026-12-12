using System.Net;

namespace Porthole.Tests.Integration;

/// <summary>
/// The server as the device and the owner's browser reach it: the Display and the Admin on their own addresses, and
/// nothing served to a request that names another host or comes from another site.
/// </summary>
public sealed class ServerTests {

	/// <summary>
	/// The Display's address serves the Display and not the Admin. The device can reach only this address, so the
	/// Admin showing up here would let the device approve commands.
	/// </summary>
	[Fact]
	public async Task Display_Root_ServesDisplayOnly() {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var body = await client.GetStringAsync(server.DisplayUrl);

				Assert.Contains("data-ui=\"display\"", body);
				Assert.DoesNotContain("data-ui=\"admin\"", body);
			}
		}
	}

	/// <summary>
	/// The Admin's address serves the Admin, on a port of its own that is never forwarded to the device.
	/// </summary>
	[Fact]
	public async Task Admin_Root_ServesAdminOnly() {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var body = await client.GetStringAsync(server.AdminUrl);

				Assert.Contains("data-ui=\"admin\"", body);
				Assert.DoesNotContain("data-ui=\"display\"", body);
			}
		}
	}

	/// <summary>
	/// The Display serves Blazor's script, without which the device's WebView shows a page that never updates. The
	/// server once answered 200 with an empty body, because Blazor's files are found through the build's manifest only
	/// when the host is told to look.
	/// </summary>
	[Fact]
	public async Task Display_BlazorScript_IsServed() {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var script = await client.GetStringAsync(new Uri(server.DisplayUrl, "_framework/blazor.web.js"));

				Assert.Contains("Blazor", script);
			}
		}
	}

	/// <summary>
	/// A request naming another host is refused. A web page that rebinds its own domain name to 127.0.0.1 sends its
	/// own name in <c>Host</c>, and must not reach either UI.
	/// </summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Request_ForeignHost_IsRefused(Boolean display) {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var request = new HttpRequestMessage(HttpMethod.Get, display ? server.DisplayUrl : server.AdminUrl);
				request.Headers.Host = "evil.example";

				var response = await client.SendAsync(request);

				Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
			}
		}
	}

	/// <summary>
	/// A request from another site is refused. A web page open in a browser on the PC can call localhost, and its
	/// <c>Origin</c> is its own site; that is how a cross-site WebSocket would drive the UI.
	/// </summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Request_ForeignOrigin_IsRefused(Boolean display) {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var request = new HttpRequestMessage(HttpMethod.Get, display ? server.DisplayUrl : server.AdminUrl);
				request.Headers.Add("Origin", "http://evil.example");

				var response = await client.SendAsync(request);

				Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
			}
		}
	}

	/// <summary>
	/// A request from the UI's own page is served. Blazor's connection sends the page's own origin, by
	/// <c>localhost</c> on the device and by either name on the PC.
	/// </summary>
	[Theory]
	[InlineData("localhost")]
	[InlineData("127.0.0.1")]
	public async Task Request_OwnOrigin_IsServed(String name) {
		await using (var server = await Server.Start(ServerTests.LocalSettings())) {
			using (var client = new HttpClient()) {
				var request = new HttpRequestMessage(HttpMethod.Get, server.DisplayUrl);
				request.Headers.Host = $"{name}:{server.DisplayUrl.Port}";
				request.Headers.Add("Origin", $"http://{name}:{server.DisplayUrl.Port}");

				var response = await client.SendAsync(request);

				Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			}
		}
	}

	/// <summary>
	/// An address with a path serves its UI under that path, and the page's base points there so Blazor's own
	/// requests stay under it too.
	/// </summary>
	[Fact]
	public async Task Address_Path_ServesUnderIt() {
		var settings = ServerTests.LocalSettings();
		settings.Display.Path = "/porthole";

		await using (var server = await Server.Start(settings)) {
			using (var client = new HttpClient()) {
				var body = await client.GetStringAsync(server.DisplayUrl);
				var script = await client.GetStringAsync(new Uri(server.DisplayUrl, "_framework/blazor.web.js"));

				Assert.EndsWith("/porthole/", server.DisplayUrl.AbsolutePath);
				Assert.Contains("data-ui=\"display\"", body);
				Assert.Contains("<base href=\"/porthole/\"", body);
				Assert.Contains("Blazor", script);
			}
		}
	}

	private static Settings LocalSettings() {
		return new Settings {
			Display = new Address { Port = 0 },
			Admin = new Address { Port = 0 },
		};
	}
}
