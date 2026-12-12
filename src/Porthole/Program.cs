namespace Porthole;

/// <summary>
/// The server's entry point: reads the settings and runs the Display and the Admin until asked to stop.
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
			await server.WaitForShutdown();
		}
	}
}
