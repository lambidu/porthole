using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Porthole.Engine.Providers;

namespace Porthole.Engine.Devices;

/// <summary>
/// Android's debug bridge, which finds the devices plugged into the PC and forwards each one's Display port back to
/// the PC.
/// </summary>
public sealed class Adb {
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

	private readonly ToolPath tools;

	/// <summary>
	/// Creates the bridge.
	/// </summary>
	/// <param name="tools">
	/// Where <c>adb</c> is looked up.
	/// </param>
	public Adb(ToolPath tools) {
		ArgumentNullException.ThrowIfNull(tools);

		this.tools = tools;
	}

	/// <summary>
	/// Whether <c>adb</c> is on the tool path.
	/// </summary>
	public Boolean Installed {
		get {
			return this.tools.Find("adb") is not null;
		}
	}

	/// <summary>
	/// Lists the devices adb can see.
	/// </summary>
	/// <returns>
	/// Each device, in adb's order.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	/// adb is missing, failed or did not answer in time.
	/// </exception>
	public async Task<IReadOnlyList<ConnectedDevice>> List() {
		var output = await this.Run(["devices", "-l"]).ConfigureAwait(false);
		return [.. output.Split('\n').Skip(1).Select((line) => {
			return line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		}).Where((fields) => {
			return fields.Length >= 2;
		}).Select((fields) => {
			var model = fields.Skip(2).FirstOrDefault((field) => {
				return field.StartsWith("model:", StringComparison.Ordinal);
			})?["model:".Length..].Replace('_', ' ') ?? String.Empty;
			return new ConnectedDevice(fields[0], fields[1], model);
		})];
	}

	/// <summary>
	/// Forwards a device's port 5090, which it always loads the Display from, to a port on the PC.
	/// </summary>
	/// <param name="serial">
	/// The device's serial.
	/// </param>
	/// <param name="port">
	/// The PC's port that serves the device its layout.
	/// </param>
	/// <returns>
	/// A task that completes once adb has set the forward up.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	/// adb is missing, failed or did not answer in time.
	/// </exception>
	public async Task Reverse(String serial, Int32 port) {
		ArgumentNullException.ThrowIfNull(serial);

		await this.Run(["-s", serial, "reverse", "tcp:5090", $"tcp:{port}"]).ConfigureAwait(false);
	}

	/// <summary>
	/// Every change to the devices adb sees, each time as the whole list, until adb's server goes away or tracking is
	/// cancelled.
	/// </summary>
	/// <param name="cancellation">
	/// Stops tracking and ends adb's process.
	/// </param>
	/// <returns>
	/// The lists, the current one first. Devices come without a model, which adb does not send here.
	/// </returns>
	public async IAsyncEnumerable<IReadOnlyList<ConnectedDevice>> Track([EnumeratorCancellation] CancellationToken cancellation) {
		using (var process = this.Start(["track-devices"])) {
			var stream = process.StandardOutput.BaseStream;
			var header = new Byte[4];
			try {
				while (true) {
					try {
						await stream.ReadExactlyAsync(header, cancellation).ConfigureAwait(false);
					} catch (EndOfStreamException) {
						yield break;
					}
					var body = new Byte[Convert.ToInt32(Encoding.ASCII.GetString(header), 16)];
					await stream.ReadExactlyAsync(body, cancellation).ConfigureAwait(false);
					yield return [.. Encoding.ASCII.GetString(body).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select((line) => {
						return line.Split('\t');
					}).Where((fields) => {
						return fields.Length >= 2;
					}).Select((fields) => {
						return new ConnectedDevice(fields[0], fields[1], String.Empty);
					})];
				}
			} finally {
				if (!process.HasExited) {
					process.Kill(true);
				}
			}
		}
	}

	private Process Start(String[] arguments) {
		var program = this.tools.Find("adb");
		if (program is null) {
			throw new InvalidOperationException("adb was not found on the tool path.");
		}
		var start = new ProcessStartInfo(program) {
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		foreach (var argument in arguments) {
			start.ArgumentList.Add(argument);
		}
		return Process.Start(start) ?? throw new InvalidOperationException("adb did not start.");
	}

	private async Task<String> Run(String[] arguments) {
		using (var process = this.Start(arguments)) {
			using (var timeout = new CancellationTokenSource(Adb.Limit)) {
				try {
					var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
					var error = process.StandardError.ReadToEndAsync(timeout.Token);
					await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
					if (process.ExitCode != 0) {
						throw new InvalidOperationException($"adb exited with {process.ExitCode}: {(await error.ConfigureAwait(false)).Trim()}");
					}
					return (await output.ConfigureAwait(false)).Replace("\r", String.Empty);
				} catch (OperationCanceledException) {
					process.Kill(true);
					throw new InvalidOperationException("adb did not answer within 10 seconds and was stopped.");
				}
			}
		}
	}
}
