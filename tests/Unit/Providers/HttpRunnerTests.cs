using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Porthole.Engine.Definitions;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Providers;

/// <summary>
/// A runner reading a Table from JSON over a Unix socket, as Docker's containers are read.
/// </summary>
public sealed class HttpRunnerTests : IAsyncLifetime {
	private const String Containers = """
		[
			{ "Id": "a1", "Names": ["/blog"], "Labels": { "com.docker.compose.project": "storefront" }, "State": "running", "Status": "Up 7 hours" },
			{ "Id": "b2", "Names": ["/solo"], "Labels": {}, "State": "exited", "Status": "Exited (0) 2 days ago" }
		]
		""";

	private readonly String socket = Path.Combine(Path.GetTempPath(), $"porthole-{Guid.NewGuid():N}.sock");
	private WebApplication? docker;

	/// <summary>
	/// Every element the rows path finds becomes a row, each column read by its path and reworked by its value.
	/// </summary>
	[Fact]
	public async Task Fetch_HttpSocket_ReadsTable() {
		var runner = new Runner(Provider.Parse(this.Definition(), "docker.xml"), new ToolPath([]), "linux");

		await runner.Fetch(DateTimeOffset.Now);

		var state = runner.Outputs["containers"];
		Assert.Equal(Freshness.Fresh, state.Freshness);
		Assert.NotNull(state.Rows);
		Assert.Equal(2, state.Rows.Count);
		Assert.Equal("blog", state.Rows[0]["name"]);
		Assert.Equal("storefront", state.Rows[0]["project"]);
		Assert.Equal("running", state.Rows[0]["state"]);
		Assert.Equal("solo", state.Rows[1]["name"]);
		Assert.Null(state.Rows[1]["project"]);
	}

	/// <summary>
	/// A column the output does not declare is an error in the file.
	/// </summary>
	[Fact]
	public void Parse_UndeclaredColumn_Fails() {
		var error = Assert.Throws<DefinitionException>(() => {
			Provider.Parse(this.Definition().Replace("columns=\"id,name,project,state\"", "columns=\"id,name,state\""), "docker.xml");
		});

		Assert.Contains("project", error.Message);
	}

	/// <inheritdoc />
	public async Task InitializeAsync() {
		var builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.ConfigureKestrel((kestrel) => {
			kestrel.ListenUnixSocket(this.socket);
		});
		this.docker = builder.Build();
		this.docker.MapGet("/containers/json", () => {
			return Results.Text(HttpRunnerTests.Containers, "application/json");
		});
		await this.docker.StartAsync();
	}

	/// <inheritdoc />
	public async Task DisposeAsync() {
		await this.docker!.DisposeAsync();
		File.Delete(this.socket);
	}

	private String Definition() {
		return $"""
			<Provider name="docker">
				<Output name="containers" shape="Table" columns="id,name,project,state" />
				<Implementation type="http" interval="5s">
					<Http socket="{this.socket}" />
					<Fill output="containers">
						<Get path="/containers/json?all=true" format="json" />
						<Rows path="$[*]">
							<Column name="id" path="$.Id" />
							<Column name="name" path="$.Names[0]" value="trim(it, '/')" />
							<Column name="project" path="$.Labels['com.docker.compose.project']" />
							<Column name="state" path="$.State" />
						</Rows>
					</Fill>
				</Implementation>
			</Provider>
			""";
	}
}
