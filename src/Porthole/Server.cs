using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Porthole.Admin;
using Porthole.Display;

namespace Porthole;

/// <summary>
/// The running server: the Display and the Admin, each a web application on its own address, so that the port
/// forwarded to the device never serves the Admin.
/// </summary>
public sealed class Server : IAsyncDisposable {
	private readonly WebApplication display;
	private readonly WebApplication admin;

	private Server(WebApplication display, WebApplication admin) {
		this.display = display;
		this.admin = admin;
	}

	/// <summary>
	/// The Display's address as it was bound, ending in <c>/</c>.
	/// </summary>
	public Uri DisplayUrl { get; private set; } = new Uri("http://127.0.0.1/");

	/// <summary>
	/// The Admin's address as it was bound, ending in <c>/</c>.
	/// </summary>
	public Uri AdminUrl { get; private set; } = new Uri("http://127.0.0.1/");

	/// <summary>
	/// Builds and starts both UIs on their addresses.
	/// </summary>
	/// <param name="settings">
	/// The addresses to listen on.
	/// </param>
	/// <returns>
	/// The started server.
	/// </returns>
	public static async Task<Server> Start(Settings settings) {
		ArgumentNullException.ThrowIfNull(settings);

		var server = new Server(Server.Build<DisplayApp>(settings.Display), Server.Build<AdminApp>(settings.Admin));
		await server.display.StartAsync().ConfigureAwait(false);
		await server.admin.StartAsync().ConfigureAwait(false);
		server.DisplayUrl = Server.BoundUrl(server.display, settings.Display);
		server.AdminUrl = Server.BoundUrl(server.admin, settings.Admin);
		return server;
	}

	/// <summary>
	/// Waits until the server is asked to stop, for example by Ctrl+C or the service manager.
	/// </summary>
	/// <returns>
	/// A task that completes once both UIs have stopped.
	/// </returns>
	public async Task WaitForShutdown() {
		await Task.WhenAll(this.display.WaitForShutdownAsync(), this.admin.WaitForShutdownAsync()).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync() {
		await this.display.DisposeAsync().ConfigureAwait(false);
		await this.admin.DisposeAsync().ConfigureAwait(false);
	}

	private static WebApplication Build<TRoot>(Address address) {
		var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
			ApplicationName = typeof(Server).Assembly.GetName().Name,
			ContentRootPath = AppContext.BaseDirectory,
		});
		builder.WebHost.UseUrls($"http://{address.Host}:{address.Port}");
		// Blazor's own scripts live in the framework's packs until the app is published; the build's manifest
		// points at them, and the host reads it only outside Development unless asked to.
		builder.WebHost.UseStaticWebAssets();
		builder.Services.AddRazorComponents().AddInteractiveServerComponents();

		var app = builder.Build();
		var path = address.Path.TrimEnd('/');
		if (path.Length > 0) {
			app.UsePathBase(path);
		}
		app.UseMiddleware<OwnOriginOnly>();
		app.UseAntiforgery();
		app.MapStaticAssets();
		app.MapRazorComponents<TRoot>().AddInteractiveServerRenderMode();
		return app;
	}

	private static Uri BoundUrl(WebApplication app, Address address) {
		var bound = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
		return new Uri(bound, $"{address.Path.TrimEnd('/')}/");
	}
}
