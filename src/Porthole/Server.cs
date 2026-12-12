using Blazorify.Bootstrap;
using Blazorify.Charts;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Porthole.Admin;
using Porthole.Display;
using Porthole.Engine.Definitions;
using Porthole.Engine.Devices;
using Porthole.Engine.Providers;
using Porthole.Engine.Themes;
using Porthole.Engine.Widgets;

namespace Porthole;

/// <summary>
/// The running server: the Display and the Admin, each a web application on its own address, so that the port
/// forwarded to the device never serves the Admin.
/// </summary>
public sealed class Server : IAsyncDisposable {
	private readonly DefinitionStore store;
	private readonly ProviderHost host;
	private readonly WebApplication display;
	private readonly WebApplication admin;

	private Server(DefinitionStore store, ProviderHost host, WebApplication display, WebApplication admin) {
		this.store = store;
		this.host = host;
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
	/// Runs the providers that both UIs show.
	/// </summary>
	public ProviderHost Host {
		get {
			return this.host;
		}
	}

	/// <summary>
	/// Builds and starts both UIs on their addresses.
	/// </summary>
	/// <param name="settings">
	/// The addresses to listen on, the data folder and the layout to show.
	/// </param>
	/// <returns>
	/// The started server.
	/// </returns>
	public static async Task<Server> Start(Settings settings) {
		ArgumentNullException.ThrowIfNull(settings);

		var store = new DefinitionStore(settings.DataFolder, new KitRegistry([typeof(BuiCard).Assembly, typeof(Sparkline).Assembly]));
		store.Load();
		store.Watch();
		var tools = ToolPath.FromEnvironment(settings.Tools);
		var approvals = new ApprovalStore(settings.DataFolder);
		var host = new ProviderHost(store, approvals, tools, ProviderHost.CurrentOs);
		var themes = new ThemeCompiler(settings.DataFolder);
		var views = new ViewStateStore(Path.Combine(settings.DataFolder, "state"));
		var screen = new Screen();
		// Both UIs share one store and one provider host, so the Admin and the Display show the same values from
		// the same runners.
		void Share(IServiceCollection services) {
			services.AddSingleton(store);
			services.AddSingleton(host);
			services.AddSingleton(themes);
			services.AddSingleton(views);
			services.AddSingleton(screen);
			services.AddSingleton(new DisplayOptions { Layout = settings.Layout, Port = settings.Display.Port });
		}
		var display = Server.Build<DisplayApp>(settings.Display, Share);
		display.MapPost("/screen", (Measured measured) => {
			if (measured.Width <= 0 || measured.Height <= 0) {
				return Results.BadRequest();
			}
			screen.Measure(measured.Width, measured.Height);
			return Results.NoContent();
		});
		var server = new Server(store, host, display, Server.Build<AdminApp>(settings.Admin, (services) => {
			Share(services);
			services.AddSingleton<LayoutDraft>();
			services.AddSingleton(tools);
			services.AddSingleton(approvals);
			services.AddSingleton(new Adb(tools));
			services.AddSingleton(new DeviceStore(settings.DataFolder));
		}));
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
		await this.host.DisposeAsync().ConfigureAwait(false);
		this.store.Dispose();
	}

	private static WebApplication Build<TRoot>(Address address, Action<IServiceCollection> share) {
		var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
			ApplicationName = typeof(Server).Assembly.GetName().Name,
			ContentRootPath = AppContext.BaseDirectory,
		});
		builder.WebHost.UseUrls($"http://{address.Host}:{address.Port}");
		// Blazor's own scripts live in the framework's packs until the app is published; the build's manifest
		// points at them, and the host reads it only outside Development unless asked to.
		builder.WebHost.UseStaticWebAssets();
		builder.Services.AddRazorComponents().AddInteractiveServerComponents();
		share(builder.Services);

		var app = builder.Build();
		var path = address.Path.TrimEnd('/');
		if (path.Length > 0) {
			app.UsePathBase(path);
		}
		app.UseMiddleware<OwnOriginOnly>();
		app.UseAntiforgery();
		app.MapStaticAssets();
		app.MapGet("/themes/{name}.css", (String name, ThemeCompiler themes) => {
			return themes.Find(name) is Theme theme ? Results.Text(theme.Css, "text/css") : Results.NotFound();
		});
		app.MapGet("/boot", () => {
			return Results.Text(Boot.ID);
		});
		app.MapRazorComponents<TRoot>().AddInteractiveServerRenderMode();
		return app;
	}

	private static Uri BoundUrl(WebApplication app, Address address) {
		var bound = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
		return new Uri(bound, $"{address.Path.TrimEnd('/')}/");
	}

	// The size a Display measured itself at, in CSS pixels.
	private sealed record Measured(Int32 Width, Int32 Height);
}
