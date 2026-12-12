using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Providers;

/// <summary>
/// A runner fetching, extracting and keeping a provider's outputs, as the Display will read them.
/// </summary>
public sealed class RunnerTests : IDisposable {
	private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// Before its first fetch an output is waiting, so a widget shows that instead of a zero.
	/// </summary>
	[Fact]
	public void Output_BeforeFetch_IsWaiting() {
		var runner = this.FileRunner("cpu  100 0 50 850");

		Assert.Equal(Freshness.Waiting, runner.Outputs["total"].Freshness);
		Assert.Null(runner.Outputs["total"].Latest);
	}

	/// <summary>
	/// CPU use from two samples of <c>/proc/stat</c>: 25% of the ticks between them were not idle.
	/// </summary>
	[Fact]
	public async Task Fetch_FileTwice_ComputesRate() {
		var runner = this.FileRunner("cpu  100 0 50 850");
		await runner.Fetch(RunnerTests.Start);
		File.WriteAllText(Path.Combine(this.folder, "stat"), "cpu  150 0 75 925");

		await runner.Fetch(RunnerTests.Start.AddSeconds(2));

		var output = runner.Outputs["total"];
		Assert.Equal(Freshness.Fresh, output.Freshness);
		Assert.Equal(50.0, output.Latest!.Value);
		Assert.Equal("%", output.Latest.Unit);
		Assert.Equal(100.0, output.Latest.Max);
	}

	/// <summary>
	/// A command's output is read as CSV, and a fill can work out its maximum from it, as VRAM's total comes from
	/// <c>nvidia-smi</c>.
	/// </summary>
	[Fact]
	public async Task Fetch_Command_ReadsCsv() {
		var runner = new Runner(Provider.Parse("""
			<Provider name="gpu">
				<Output name="vram" shape="Metric" unit="MiB" />
				<Implementation type="command" interval="1s">
					<Command program="echo"><Arg>3456, 8192</Arg></Command>
					<Fill output="vram"><Csv /><Value>csv[0]</Value><Max>csv[1]</Max></Fill>
				</Implementation>
			</Provider>
			""", "gpu.xml"), new ToolPath(["/usr/bin", "/bin"]), "linux");

		await runner.Fetch(RunnerTests.Start);

		var metric = runner.Outputs["vram"].Latest!;
		Assert.Equal(3456.0, metric.Value);
		Assert.Equal(8192.0, metric.Max);
	}

	/// <summary>
	/// The text an output was read from is kept, even before a rate has a value, so the Admin can show it.
	/// </summary>
	[Fact]
	public async Task Fetch_File_KeepsRaw() {
		var runner = this.FileRunner("cpu  100 0 50 850");

		await runner.Fetch(RunnerTests.Start);

		Assert.Equal("cpu  100 0 50 850", runner.Outputs["total"].Raw);
	}

	/// <summary>
	/// When the text does not fit the fill, the error comes with the text, so the author sees why.
	/// </summary>
	[Fact]
	public async Task Fetch_NoMatch_KeepsRawWithError() {
		var runner = this.FileRunner("nothing here");

		await runner.Fetch(RunnerTests.Start);

		var output = runner.Outputs["total"];
		Assert.StartsWith("The pattern did not match", output.Error);
		Assert.Equal("nothing here", output.Raw);
	}

	/// <summary>
	/// A failed fetch keeps the last value, marks it stale and carries the error, so the Display shows what it
	/// last knew rather than going blank.
	/// </summary>
	[Fact]
	public async Task Fetch_Failure_KeepsLastValueStale() {
		var runner = this.FileRunner("cpu  100 0 50 850");
		await runner.Fetch(RunnerTests.Start);
		File.WriteAllText(Path.Combine(this.folder, "stat"), "cpu  150 0 75 925");
		await runner.Fetch(RunnerTests.Start.AddSeconds(2));
		File.Delete(Path.Combine(this.folder, "stat"));

		await runner.Fetch(RunnerTests.Start.AddSeconds(4));

		var output = runner.Outputs["total"];
		Assert.Equal(Freshness.Stale, output.Freshness);
		Assert.Equal(50.0, output.Latest!.Value);
		Assert.Contains("stat", output.Error);
	}

	/// <summary>
	/// A command that runs too long is stopped and reported, so one hung tool cannot stall its provider.
	/// </summary>
	[Fact]
	public async Task Fetch_SlowCommand_TimesOut() {
		var runner = new Runner(Provider.Parse("""
			<Provider name="slow">
				<Output name="value" shape="Metric" />
				<Implementation type="command" interval="1s" timeout="200ms">
					<Command program="sleep"><Arg>5</Arg></Command>
					<Fill output="value"><Value>1</Value></Fill>
				</Implementation>
			</Provider>
			""", "slow.xml"), new ToolPath(["/usr/bin", "/bin"]), "linux");

		var started = DateTime.UtcNow;
		await runner.Fetch(RunnerTests.Start);

		Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(3));
		Assert.Equal(Freshness.Stale, runner.Outputs["value"].Freshness);
		Assert.Contains("200", runner.Outputs["value"].Error);
	}

	/// <summary>
	/// Subscribers hear about a value only when it changed, so an unchanged CPU reading redraws nothing on the
	/// device.
	/// </summary>
	[Fact]
	public async Task Fetch_Unchanged_DoesNotNotify() {
		var runner = new Runner(Provider.Parse("""
			<Provider name="fixed">
				<Output name="value" shape="Metric" />
				<Implementation type="command" interval="1s">
					<Command program="echo"><Arg>7</Arg></Command>
					<Fill output="value"><Csv /><Value>csv[0]</Value></Fill>
				</Implementation>
			</Provider>
			""", "fixed.xml"), new ToolPath(["/usr/bin", "/bin"]), "linux");
		var changes = 0;
		runner.Changed += (output) => {
			changes++;
		};

		await runner.Fetch(RunnerTests.Start);
		await runner.Fetch(RunnerTests.Start.AddSeconds(1));

		Assert.Equal(1, changes);
	}

	/// <summary>
	/// Metric values are kept as history, up to the limit, oldest dropped first, for charts.
	/// </summary>
	[Fact]
	public async Task Fetch_KeepsHistoryUpToLimit() {
		var runner = this.FileRunner("cpu  100 0 50 850", 2);
		var ticks = new[] { "cpu  150 0 75 925", "cpu  200 0 100 1000", "cpu  350 0 100 1000" };
		await runner.Fetch(RunnerTests.Start);
		for (var i = 0; i < ticks.Length; i++) {
			File.WriteAllText(Path.Combine(this.folder, "stat"), ticks[i]);
			await runner.Fetch(RunnerTests.Start.AddSeconds(2 * (i + 1)));
		}

		var history = runner.Outputs["total"].History;

		Assert.Equal([50.0, 100.0], history.Select((sample) => {
			return sample.Value;
		}));
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private Runner FileRunner(String content, Int32 history = 100) {
		var path = Path.Combine(this.folder, "stat");
		File.WriteAllText(path, content);
		var provider = Provider.Parse($"""
			<Provider name="cpu">
				<Output name="total" shape="Metric" unit="%" max="100" />
				<Implementation os="linux" type="file" interval="2s">
					<File path="{path}" />
					<Fill output="total">
						<Regex pattern="^cpu\s+(?&lt;user&gt;\d+)\s+(?&lt;nice&gt;\d+)\s+(?&lt;system&gt;\d+)\s+(?&lt;idle&gt;\d+)" />
						<Value>100 * (1 - rate(idle) / rate(user + nice + system + idle))</Value>
					</Fill>
				</Implementation>
			</Provider>
			""", "cpu.xml");
		return new Runner(provider, new ToolPath(["/usr/bin", "/bin"]), "linux", history);
	}
}
