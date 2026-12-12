using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Providers;

/// <summary>
/// Reading a provider definition: its contract, its implementations and what is wrong with a file that cannot load.
/// </summary>
public sealed class ProviderTests {

	/// <summary>
	/// A provider that runs a command or declares an action needs the owner's approval; one that only reads does not.
	/// </summary>
	[Fact]
	public void Parse_CommandOrAction_NeedsApproval() {
		var reads = Provider.Parse("""
			<Provider name="cpu">
				<Output name="total" shape="Metric" />
				<Implementation type="file" interval="2s"><File path="/proc/stat" /><Fill output="total"><Value>1</Value></Fill></Implementation>
			</Provider>
			""", "cpu.xml");
		var runs = Provider.Parse("""
			<Provider name="gpu">
				<Output name="load" shape="Metric" />
				<Implementation type="command" interval="2s"><Command program="nvidia-smi" /><Fill output="load"><Value>1</Value></Fill></Implementation>
			</Provider>
			""", "gpu.xml");
		var writes = Provider.Parse("""
			<Provider name="files">
				<Output name="count" shape="Metric" />
				<Actions><Action name="touch" params="name" /></Actions>
				<Implementation type="file" interval="2s">
					<File path="/tmp/files" />
					<Fill output="count"><Value>1</Value></Fill>
					<Run action="touch" program="touch"><Arg>/tmp/{name}</Arg></Run>
				</Implementation>
			</Provider>
			""", "files.xml");

		Assert.False(reads.NeedsApproval);
		Assert.True(runs.NeedsApproval);
		Assert.True(writes.NeedsApproval);
	}

	/// <summary>
	/// A provider carries its file's name and a hash of its content, so an approval names exactly what was read.
	/// </summary>
	[Fact]
	public void Parse_Provider_HashesItsContent() {
		var first = Provider.Parse("""<Provider name="a"><Output name="v" shape="Metric" /></Provider>""", "/data/providers/a.xml");
		var same = Provider.Parse("""<Provider name="a"><Output name="v" shape="Metric" /></Provider>""", "/data/providers/a.xml");
		var edited = Provider.Parse("""<Provider name="a"><Output name="w" shape="Metric" /></Provider>""", "/data/providers/a.xml");

		Assert.Equal("a.xml", first.File);
		Assert.Matches("^[0-9a-f]{64}$", first.Hash);
		Assert.Equal(first.Hash, same.Hash);
		Assert.NotEqual(first.Hash, edited.Hash);
	}

	/// <summary>
	/// The CPU provider from the spec loads: one Metric output, and a Linux implementation that reads
	/// <c>/proc/stat</c> every 2 s.
	/// </summary>
	[Fact]
	public void Parse_CpuProvider_ReadsContractAndImplementation() {
		var provider = Provider.Parse("""
			<Provider name="cpu">
				<Output name="total" shape="Metric" unit="%" max="100" />
				<Implementation os="linux" type="file" interval="2s">
					<File path="/proc/stat" />
					<Fill output="total">
						<Regex pattern="^cpu\s+(?&lt;user&gt;\d+)" />
						<Value>rate(user)</Value>
					</Fill>
				</Implementation>
			</Provider>
			""", "cpu.xml");

		Assert.Equal("cpu", provider.Name);
		var output = Assert.Single(provider.Outputs);
		Assert.Equal("total", output.Name);
		Assert.Equal(Shape.Metric, output.Shape);
		Assert.Equal("%", output.Unit);
		Assert.Equal(100.0, output.Max);
		var implementation = Assert.Single(provider.Implementations);
		Assert.Equal(["linux"], implementation.Os);
		Assert.Equal(ProviderType.File, implementation.Type);
		Assert.Equal(TimeSpan.FromSeconds(2), implementation.Interval);
		Assert.Equal("/proc/stat", implementation.Path);
		Assert.Equal("total", Assert.Single(implementation.Fills).Output);
	}

	/// <summary>
	/// A command implementation keeps its program and every argument as given, one value each, never split.
	/// </summary>
	[Fact]
	public void Parse_Command_KeepsArgumentsWhole() {
		var provider = Provider.Parse("""
			<Provider name="gpu">
				<Output name="load" shape="Metric" />
				<Implementation type="command" interval="500ms" requires="nvidia-smi">
					<Command program="nvidia-smi">
						<Arg>--query-gpu=utilization.gpu,memory.used</Arg>
						<Arg>two words</Arg>
					</Command>
					<Fill output="load"><Csv /><Value>csv[0]</Value></Fill>
				</Implementation>
			</Provider>
			""", "gpu.xml");

		var implementation = Assert.Single(provider.Implementations);
		Assert.Empty(implementation.Os);
		Assert.Equal(["nvidia-smi"], implementation.Requires);
		Assert.Equal(TimeSpan.FromMilliseconds(500), implementation.Interval);
		Assert.Equal("nvidia-smi", implementation.Program);
		Assert.Equal(["--query-gpu=utilization.gpu,memory.used", "two words"], implementation.Arguments);
	}

	/// <summary>
	/// A broken file says which file and line, so the Admin can point at it.
	/// </summary>
	[Theory]
	[InlineData("<Provider><Output name=\"a\" shape=\"Metric\" /></Provider>", "name")]
	[InlineData("<Provider name=\"p\">\n<Output name=\"a\" shape=\"Blob\" /></Provider>", "Blob")]
	[InlineData("<Provider name=\"p\"><Output name=\"a\" shape=\"Metric\" /><Implementation type=\"file\" interval=\"soon\"><File path=\"/x\" /></Implementation></Provider>", "soon")]
	[InlineData("<Provider name=\"p\"><Output name=\"a\" shape=\"Metric\" /><Implementation type=\"file\" interval=\"1s\"><File path=\"/x\" /><Fill output=\"b\"><Value>1</Value></Fill></Implementation></Provider>", "'b'")]
	[InlineData("<Provider name=\"p\"><Output name=\"a\" shape=\"Metric\" /><Implementation type=\"file\" interval=\"1s\"><File path=\"/x\" /><Fill output=\"a\"><Value>exec()</Value></Fill></Implementation></Provider>", "exec")]
	public void Parse_Broken_SaysWhatAndWhere(String xml, String mentioned) {
		var error = Assert.Throws<DefinitionException>(() => {
			Provider.Parse(xml, "broken.xml");
		});

		Assert.Contains(mentioned, error.Message);
		Assert.Equal("broken.xml", error.File);
		Assert.True(error.Line >= 1);
	}

	/// <summary>
	/// The first implementation that fits the machine is picked: its OS, then the tools it requires.
	/// </summary>
	[Fact]
	public void Pick_FirstThatFits() {
		var provider = Provider.Parse("""
			<Provider name="gpu">
				<Output name="load" shape="Metric" />
				<Implementation type="command" interval="1s" requires="no-such-tool-anywhere"><Command program="no-such-tool-anywhere" /><Fill output="load"><Value>1</Value></Fill></Implementation>
				<Implementation os="windows" type="command" interval="1s"><Command program="cmd" /><Fill output="load"><Value>2</Value></Fill></Implementation>
				<Implementation os="linux" type="command" interval="1s" requires="echo"><Command program="echo" /><Fill output="load"><Value>3</Value></Fill></Implementation>
			</Provider>
			""", "gpu.xml");

		var picked = provider.Pick("linux", new ToolPath(["/usr/bin", "/bin"]));

		Assert.Same(provider.Implementations[2], picked);
	}

	/// <summary>
	/// When nothing fits, nothing is picked, and the Admin shows the provider as not available on this machine.
	/// </summary>
	[Fact]
	public void Pick_NothingFits_IsNull() {
		var provider = Provider.Parse("""
			<Provider name="cpu">
				<Output name="total" shape="Metric" />
				<Implementation os="windows" type="command" interval="1s"><Command program="cmd" /><Fill output="total"><Value>1</Value></Fill></Implementation>
			</Provider>
			""", "cpu.xml");

		Assert.Null(provider.Pick("linux", new ToolPath(["/usr/bin"])));
	}
}
