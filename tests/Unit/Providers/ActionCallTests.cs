using Porthole.Engine.Expressions;
using Porthole.Engine.Providers;

namespace Porthole.Tests.Unit.Providers;

/// <summary>
/// Reading the action a placement binds to a widget, such as <c>docker.restart(container: row.id)</c>.
/// </summary>
public sealed class ActionCallTests {

	/// <summary>
	/// The provider, the action and each named argument's expression are read.
	/// </summary>
	[Fact]
	public void Parse_ReadsProviderActionAndArguments() {
		var call = ActionCall.Parse("docker.stop-project(project: row.project, after: 'now')");

		Assert.Equal("docker", call.Provider);
		Assert.Equal("stop-project", call.Action);
		Assert.Equal(["project", "after"], call.Arguments.Keys);
		var scope = new Scope();
		scope.Values["row"] = new Dictionary<String, Object?> { ["project"] = "storefront" };
		Assert.Equal("storefront", call.Arguments["project"].Evaluate(scope));
	}

	/// <summary>
	/// Text that is not <c>provider.action(name: value, …)</c> is refused.
	/// </summary>
	[Theory]
	[InlineData("restart(container: row.id)")]
	[InlineData("docker.restart")]
	[InlineData("docker.restart(row.id)")]
	public void Parse_Malformed_IsRefused(String text) {
		Assert.Throws<ExpressionException>(() => {
			ActionCall.Parse(text);
		});
	}
}
