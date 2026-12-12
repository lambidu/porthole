using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Porthole.Engine.Expressions;

namespace Porthole.Engine.Providers;

/// <summary>
/// Runs one provider: fetches its raw data on its interval with the implementation that fits this machine, fills
/// its outputs, keeps their history, and tells subscribers what changed.
/// </summary>
public sealed class Runner {
	private const Int32 OutputLimit = 1024 * 1024;

	// One client per socket, shared by every runner, so connections are reused between fetches.
	private static readonly ConcurrentDictionary<String, HttpClient> Clients = new ConcurrentDictionary<String, HttpClient>();

	private readonly ToolPath tools;
	private readonly Int32 historyLimit;
	private readonly Samples samples = new Samples();
	// One fetch at a time, so a fetch that began before an action can never land after the one the action asked for.
	private readonly SemaphoreSlim fetching = new SemaphoreSlim(1, 1);
	private readonly ConcurrentDictionary<String, OutputState> outputs = new ConcurrentDictionary<String, OutputState>();

	/// <summary>
	/// Creates a runner and picks its implementation.
	/// </summary>
	/// <param name="provider">
	/// The provider to run.
	/// </param>
	/// <param name="tools">
	/// Where its programs and required tools are looked for.
	/// </param>
	/// <param name="os">
	/// This machine's OS: <c>linux</c>, <c>windows</c> or <c>macos</c>.
	/// </param>
	/// <param name="historyLimit">
	/// How many values each Metric output keeps.
	/// </param>
	public Runner(Provider provider, ToolPath tools, String os, Int32 historyLimit = 1800) {
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentNullException.ThrowIfNull(tools);

		this.Provider = provider;
		this.tools = tools;
		this.historyLimit = historyLimit;
		this.Implementation = provider.Pick(os, tools);
		foreach (var output in provider.Outputs) {
			var error = this.Implementation is null ? "No implementation fits this machine." : null;
			this.outputs[output.Name] = new OutputState(output, Freshness.Waiting, null, error, []);
		}
	}

	/// <summary>
	/// Raised with an output's new state whenever its value, freshness or error changes.
	/// </summary>
	public event Action<OutputState>? Changed;

	/// <summary>
	/// The provider being run.
	/// </summary>
	public Provider Provider { get; }

	/// <summary>
	/// The implementation that fits this machine, or null when none does.
	/// </summary>
	public Implementation? Implementation { get; }

	/// <summary>
	/// Every output's current state, by output name.
	/// </summary>
	public IReadOnlyDictionary<String, OutputState> Outputs {
		get {
			return this.outputs;
		}
	}

	/// <summary>
	/// Fetches on the implementation's interval until cancelled.
	/// </summary>
	/// <param name="cancellation">
	/// Stops the runner.
	/// </param>
	/// <returns>
	/// A task that completes when the runner has stopped.
	/// </returns>
	public async Task Run(CancellationToken cancellation) {
		if (this.Implementation is null) {
			return;
		}
		using (var timer = new PeriodicTimer(this.Implementation.Interval)) {
			try {
				do {
					await this.Fetch(DateTimeOffset.Now).ConfigureAwait(false);
				} while (await timer.WaitForNextTickAsync(cancellation).ConfigureAwait(false));
			} catch (OperationCanceledException) {
				return;
			}
		}
	}

	/// <summary>
	/// Fetches once and fills every output.
	/// </summary>
	/// <param name="now">
	/// The PC's time for this fetch.
	/// </param>
	/// <returns>
	/// A task that completes when the outputs are filled.
	/// </returns>
	public async Task Fetch(DateTimeOffset now) {
		var implementation = this.Implementation;
		if (implementation is null) {
			return;
		}

		await this.fetching.WaitAsync().ConfigureAwait(false);
		try {
			var raw = String.Empty;
			var responses = new Dictionary<String, String>();
			try {
				if (implementation.Type == ProviderType.File) {
					raw = await File.ReadAllTextAsync(implementation.Path).ConfigureAwait(false);
				} else if (implementation.Type == ProviderType.Command) {
					raw = await this.RunCommand(implementation.Program, implementation.Arguments, implementation.Timeout).ConfigureAwait(false);
				} else {
					foreach (var path in implementation.Fills.Select((fill) => {
						return fill.Get;
					}).OfType<String>().Distinct()) {
						responses[path] = await Runner.Request(implementation, path).ConfigureAwait(false);
					}
				}
			} catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or HttpRequestException) {
				foreach (var fill in implementation.Fills) {
					this.Fail(fill.Output, error.Message, null);
				}
				return;
			}

			foreach (var fill in implementation.Fills) {
				var text = fill.Rows is null ? raw : responses[fill.Get!];
				try {
					if (fill.Rows is null) {
						this.Store(fill, text, now);
					} else {
						this.StoreTable(fill, text, now);
					}
				} catch (Exception error) when (error is ExpressionException or InvalidOperationException or JsonException) {
					this.Fail(fill.Output, error.Message, text);
				}
			}
		} finally {
			this.fetching.Release();
		}
	}

	private void Store(Fill fill, String raw, DateTimeOffset now) {
		var scope = new Scope { Now = now, Samples = this.samples };
		if (fill.Pattern is not null) {
			var matches = Regex.Matches(raw, fill.Pattern, RegexOptions.Multiline, TimeSpan.FromSeconds(1));
			if (matches.Count == 0) {
				throw new InvalidOperationException($"The pattern did not match: {fill.Pattern}");
			}
			var match = fill.LastMatch ? matches[^1] : matches[0];
			foreach (Group group in match.Groups) {
				if (!Char.IsDigit(group.Name[0])) {
					scope.Values[group.Name] = group.Value;
				}
			}
		}
		if (fill.Csv) {
			var line = raw.Split('\n').FirstOrDefault((candidate) => {
				return candidate.Trim().Length > 0;
			}) ?? String.Empty;
			scope.Values["csv"] = Runner.CsvFields(line.TrimEnd('\r'));
		}

		var value = Values.Number(fill.Value!.Evaluate(scope));
		var previous = this.outputs[fill.Output];
		if (value is null) {
			this.outputs[fill.Output] = previous with { Raw = raw };
			return;
		}
		var max = fill.Max is null ? previous.Output.Max : Values.Number(fill.Max.Evaluate(scope));
		var metric = new Metric(value.Value, previous.Output.Unit, max, now);
		var history = previous.History.Count < this.historyLimit ? previous.History.Append(metric) : previous.History.Skip(1).Append(metric);
		var unchanged = previous.Freshness == Freshness.Fresh && previous.Latest is not null && previous.Latest.Value == metric.Value && previous.Latest.Max == metric.Max;
		var state = new OutputState(previous.Output, Freshness.Fresh, metric, null, [.. history], null, raw);
		this.outputs[fill.Output] = state;
		if (!unchanged) {
			this.Changed?.Invoke(state);
		}
	}

	/// <summary>
	/// Runs one of the provider's actions with the chosen implementation.
	/// </summary>
	/// <param name="action">
	/// The action's name.
	/// </param>
	/// <param name="arguments">
	/// Its arguments, by param name, each a single value.
	/// </param>
	/// <returns>
	/// A task that completes when the action has run.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	/// The action is not declared, or it failed.
	/// </exception>
	public async Task RunAction(String action, IReadOnlyDictionary<String, String> arguments) {
		ArgumentNullException.ThrowIfNull(action);
		ArgumentNullException.ThrowIfNull(arguments);

		var implementation = this.Implementation ?? throw new InvalidOperationException($"'{this.Provider.Name}' has no implementation for this machine.");
		var declared = this.Provider.Actions.FirstOrDefault((candidate) => {
			return candidate.Name == action;
		}) ?? throw new InvalidOperationException($"'{this.Provider.Name}' declares no action '{action}'.");
		var rule = implementation.Runs.FirstOrDefault((candidate) => {
			return candidate.Action == action;
		}) ?? throw new InvalidOperationException($"'{this.Provider.Name}' cannot run '{action}' on this machine.");

		// Only the declared params are filled in, each as one value: escaped in a path, one argument in a command.
		String Substitute(String template, Boolean escape) {
			foreach (var name in declared.Params) {
				var value = arguments.GetValueOrDefault(name) ?? throw new InvalidOperationException($"'{action}' needs a value for '{name}'.");
				template = template.Replace($"{{{name}}}", escape ? Uri.EscapeDataString(value) : value, StringComparison.Ordinal);
			}
			return template;
		}

		if (rule.Program is not null) {
			await this.RunCommand(rule.Program, [.. rule.Arguments.Select((argument) => {
				return Substitute(argument, false);
			})], implementation.Timeout).ConfigureAwait(false);
			return;
		}
		var client = Runner.Client(implementation.Socket);
		using (var timeout = new CancellationTokenSource(implementation.Timeout)) {
			using (var request = new HttpRequestMessage(new HttpMethod(rule.Method!), Substitute(rule.Path, true))) {
				HttpResponseMessage response;
				try {
					response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
				} catch (Exception error) when (error is HttpRequestException or OperationCanceledException) {
					throw new InvalidOperationException($"'{action}' failed: {error.Message}", error);
				}
				using (response) {
					if (!response.IsSuccessStatusCode) {
						var body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
						throw new InvalidOperationException($"'{action}' failed with {(Int32)response.StatusCode}: {body.Trim()}");
					}
				}
			}
		}
	}

	private void StoreTable(Fill fill, String raw, DateTimeOffset now) {
		List<IReadOnlyDictionary<String, Object?>> rows;
		using (var document = JsonDocument.Parse(raw)) {
			rows = [.. fill.Rows!.Select(document.RootElement).Select((element) => {
				var row = new Dictionary<String, Object?>();
				foreach (var column in fill.Columns) {
					var value = Runner.Plain(column.Path.Select(element).FirstOrDefault());
					if (column.Value is not null) {
						var scope = new Scope { Now = now };
						scope.Values["it"] = value;
						value = column.Value.Evaluate(scope);
					}
					row[column.Name] = value;
				}
				return (IReadOnlyDictionary<String, Object?>)row;
			})];
		}
		var previous = this.outputs[fill.Output];
		var unchanged = previous.Freshness == Freshness.Fresh && previous.Rows is not null && JsonSerializer.Serialize(previous.Rows) == JsonSerializer.Serialize(rows);
		var state = previous with { Freshness = Freshness.Fresh, Error = null, Rows = rows, Raw = raw };
		this.outputs[fill.Output] = state;
		if (!unchanged) {
			this.Changed?.Invoke(state);
		}
	}

	private static Object? Plain(JsonElement element) {
		return element.ValueKind switch {
			JsonValueKind.String => element.GetString(),
			JsonValueKind.Number => element.GetDouble(),
			JsonValueKind.True => true,
			JsonValueKind.False => false,
			JsonValueKind.Array => element.EnumerateArray().Select(Runner.Plain).ToList(),
			JsonValueKind.Object => element.EnumerateObject().ToDictionary((property) => {
				return property.Name;
			}, (property) => {
				return Runner.Plain(property.Value);
			}),
			_ => null,
		};
	}

	private static async Task<String> Request(Implementation implementation, String path) {
		var client = Runner.Client(implementation.Socket);
		using (var timeout = new CancellationTokenSource(implementation.Timeout)) {
			try {
				return await client.GetStringAsync(path, timeout.Token).ConfigureAwait(false);
			} catch (OperationCanceledException) {
				throw new InvalidOperationException($"'{path}' took longer than {implementation.Timeout.TotalMilliseconds:0} ms and was stopped.");
			}
		}
	}

	private static HttpClient Client(String socketPath) {
		return Runner.Clients.GetOrAdd(socketPath, (socket) => {
			return new HttpClient(new SocketsHttpHandler {
				ConnectCallback = async (context, cancellation) => {
					var connection = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
					try {
						await connection.ConnectAsync(new UnixDomainSocketEndPoint(socket), cancellation).ConfigureAwait(false);
						return new NetworkStream(connection, true);
					} catch {
						connection.Dispose();
						throw;
					}
				},
			}) {
				BaseAddress = new Uri("http://localhost/"),
				MaxResponseContentBufferSize = Runner.OutputLimit,
				Timeout = Timeout.InfiniteTimeSpan,
			};
		});
	}

	private void Fail(String output, String error, String? raw) {
		var previous = this.outputs[output];
		if (previous.Freshness == Freshness.Stale && previous.Error == error) {
			this.outputs[output] = previous with { Raw = raw };
			return;
		}
		var state = previous with { Freshness = Freshness.Stale, Error = error, Raw = raw };
		this.outputs[output] = state;
		this.Changed?.Invoke(state);
	}

	private async Task<String> RunCommand(String name, IEnumerable<String> arguments, TimeSpan limit) {
		var program = this.tools.Find(name) ?? throw new InvalidOperationException($"'{name}' was not found on the tool path.");
		var start = new ProcessStartInfo(program) {
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		foreach (var argument in arguments) {
			start.ArgumentList.Add(argument);
		}

		using (var process = Process.Start(start) ?? throw new InvalidOperationException($"'{program}' did not start.")) {
			using (var timeout = new CancellationTokenSource(limit)) {
				try {
					var reading = Runner.ReadLimited(process.StandardOutput, timeout.Token);
					await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
					var output = await reading.ConfigureAwait(false);
					if (process.ExitCode != 0) {
						var error = await process.StandardError.ReadToEndAsync(timeout.Token).ConfigureAwait(false);
						throw new InvalidOperationException($"'{name}' exited with {process.ExitCode}: {error.Trim()}");
					}
					return output;
				} catch (OperationCanceledException) {
					process.Kill(true);
					throw new InvalidOperationException($"'{name}' took longer than {limit.TotalMilliseconds:0} ms and was stopped.");
				}
			}
		}
	}

	private static async Task<String> ReadLimited(StreamReader reader, CancellationToken cancellation) {
		var text = new StringBuilder();
		var buffer = new Char[4096];
		Int32 read;
		while ((read = await reader.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0) {
			if (text.Length + read > Runner.OutputLimit) {
				throw new InvalidOperationException($"The output is larger than {Runner.OutputLimit} characters.");
			}
			text.Append(buffer, 0, read);
		}
		return text.ToString();
	}

	private static List<Object?> CsvFields(String line) {
		var fields = new List<Object?>();
		var field = new StringBuilder();
		var quoted = false;
		for (var i = 0; i < line.Length; i++) {
			var character = line[i];
			if (quoted) {
				if (character == '"' && i + 1 < line.Length && line[i + 1] == '"') {
					field.Append('"');
					i++;
				} else if (character == '"') {
					quoted = false;
				} else {
					field.Append(character);
				}
			} else if (character == '"') {
				quoted = true;
			} else if (character == ',') {
				fields.Add(field.ToString().Trim());
				field.Clear();
			} else {
				field.Append(character);
			}
		}
		fields.Add(field.ToString().Trim());
		return fields;
	}
}
