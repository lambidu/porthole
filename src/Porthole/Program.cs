using Porthole.Engine.Devices;
using Porthole.Engine.Providers;

namespace Porthole;

/// <summary>
/// The server's entry point: reads the settings and runs the Display and the Admin until asked to stop, keeping every
/// device adb sees forwarded to the Display.
/// </summary>
public static class Program {

	/// <summary>
	/// Runs the server.
	/// </summary>
	/// <param name="args">
	/// The command line, in <c>--Porthole:Display:Port 5090</c> form.
	/// </param>
	/// <returns>
	/// A task that completes when the server has stopped.
	/// </returns>
	public static async Task Main(String[] args) {
		var configuration = new ConfigurationBuilder()
			.SetBasePath(AppContext.BaseDirectory)
			.AddJsonFile("appsettings.json", optional: true)
			.AddCommandLine(args)
			.Build();
		var settings = configuration.GetSection("Porthole").Get<Settings>() ?? new Settings();

		await using (var server = await Server.Start(settings)) {
			// Started here rather than by the server, so tests that start a server never touch a real device.
			using (var stopping = new CancellationTokenSource()) {
				var watching = new AdbWatcher(new Adb(ToolPath.FromEnvironment(settings.Tools)), settings.Display.Port).Run(stopping.Token);
				await server.WaitForShutdown();
				await stopping.CancelAsync();
				await watching;
			}
		}
	}
}
