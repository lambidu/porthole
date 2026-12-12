using Porthole.Engine.Expressions;

namespace Porthole.Tests.Unit.Expressions;

/// <summary>
/// The expression language: what bindings, conditions and calculations in definition files can compute, and what
/// they can never reach.
/// </summary>
public sealed class ExpressionTests {

	/// <summary>
	/// Arithmetic follows the usual precedence. The CPU provider's formula,
	/// <c>100 * (1 - rate(idle) / rate(total))</c>, depends on it.
	/// </summary>
	[Theory]
	[InlineData("1 + 2 * 3", 7.0)]
	[InlineData("(1 + 2) * 3", 9.0)]
	[InlineData("10 - 4 - 3", 3.0)]
	[InlineData("12 / 4 / 3", 1.0)]
	[InlineData("-2 * 3", -6.0)]
	public void Evaluate_Arithmetic(String text, Double expected) {
		Assert.Equal(expected, Expression.Parse(text).Evaluate(new Scope()));
	}

	/// <summary>
	/// Comparisons, logic and the conditional pick a value, as a widget picks a badge's colour from a container's
	/// state.
	/// </summary>
	[Theory]
	[InlineData("running", "Success")]
	[InlineData("exited", "Secondary")]
	public void Evaluate_Conditional(String state, String expected) {
		var scope = new Scope();
		scope.Values["row"] = new Dictionary<String, Object?> { ["state"] = state };

		var value = Expression.Parse("row.state == 'running' ? 'Success' : 'Secondary'").Evaluate(scope);

		Assert.Equal(expected, value);
	}

	/// <summary>
	/// <c>and</c>, <c>or</c>, <c>not</c> and the comparisons combine as written.
	/// </summary>
	[Theory]
	[InlineData("1 < 2 and 2 <= 2", true)]
	[InlineData("1 > 2 or 3 >= 4", false)]
	[InlineData("not (1 == 2)", true)]
	[InlineData("'a' != 'b'", true)]
	public void Evaluate_Logic(String text, Boolean expected) {
		Assert.Equal(expected, Expression.Parse(text).Evaluate(new Scope()));
	}

	/// <summary>
	/// Paths reach into records and lists, as <c>row.name</c> and <c>csv[2]</c> do in the shipped definitions.
	/// </summary>
	[Fact]
	public void Evaluate_Paths() {
		var scope = new Scope();
		scope.Values["row"] = new Dictionary<String, Object?> { ["name"] = "porthole" };
		scope.Values["csv"] = new List<Object?> { "12", "3456", "8192" };

		Assert.Equal("porthole", Expression.Parse("row.name").Evaluate(scope));
		Assert.Equal("8192", Expression.Parse("csv[2]").Evaluate(scope));
	}

	/// <summary>
	/// Text that holds a number takes part in arithmetic, because extraction rules hand over what they matched as
	/// text: <c>nvidia-smi</c>'s CSV and <c>/proc</c>'s columns.
	/// </summary>
	[Fact]
	public void Evaluate_NumericText_IsANumber() {
		var scope = new Scope();
		scope.Values["csv"] = new List<Object?> { "3456", "8192" };

		Assert.Equal(42.1875, Expression.Parse("100 * csv[0] / csv[1]").Evaluate(scope));
	}

	/// <summary>
	/// A missing value is null, and <c>??</c> falls back from it, so a widget can show a placeholder before its
	/// output has data.
	/// </summary>
	[Fact]
	public void Evaluate_Missing_FallsBack() {
		var scope = new Scope();

		Assert.Null(Expression.Parse("row.name").Evaluate(scope));
		Assert.Null(Expression.Parse("value * 2").Evaluate(scope));
		Assert.Equal("none", Expression.Parse("row.name ?? 'none'").Evaluate(scope));
	}

	/// <summary>
	/// A member of anything but a record is null, never a .NET property. Shared definitions are evaluated over
	/// fetched data, and must not reach the runtime.
	/// </summary>
	[Theory]
	[InlineData("'text'.Length")]
	[InlineData("value.GetType")]
	public void Evaluate_DotNetMembers_AreUnreachable(String text) {
		var scope = new Scope();
		scope.Values["value"] = 3.0;

		Assert.Null(Expression.Parse(text).Evaluate(scope));
	}

	/// <summary>
	/// A function not on the allowlist is refused when the file is loaded, not when it first runs.
	/// </summary>
	[Fact]
	public void Parse_UnknownFunction_IsRefused() {
		var error = Assert.Throws<ExpressionException>(() => {
			Expression.Parse("exec('rm')");
		});

		Assert.Contains("exec", error.Message);
	}

	/// <summary>
	/// A malformed expression is refused with where it went wrong, so the Admin can point at it.
	/// </summary>
	[Theory]
	[InlineData("1 +", 3)]
	[InlineData("(1 + 2", 6)]
	[InlineData("1 2", 2)]
	public void Parse_Malformed_SaysWhere(String text, Int32 position) {
		var error = Assert.Throws<ExpressionException>(() => {
			Expression.Parse(text);
		});

		Assert.Equal(position, error.Position);
	}

	/// <summary>
	/// The first functions compute what the shipped definitions and widgets need.
	/// </summary>
	[Theory]
	[InlineData("round(3.14159, 2)", 3.14)]
	[InlineData("round(2.5, 0)", 3.0)]
	[InlineData("min(4, 2, 8)", 2.0)]
	[InlineData("max(4, 2, 8)", 8.0)]
	[InlineData("clamp(120, 0, 100)", 100.0)]
	[InlineData("percent(3456, 8192)", 42.1875)]
	public void Evaluate_NumberFunctions(String text, Double expected) {
		Assert.Equal(expected, Expression.Parse(text).Evaluate(new Scope()));
	}

	/// <summary>
	/// <c>bytes</c>, <c>duration</c> and <c>ago</c> print sizes and times the way a widget shows them.
	/// </summary>
	[Fact]
	public void Evaluate_TextFunctions() {
		var scope = new Scope { Now = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero) };
		scope.Values["started"] = new DateTimeOffset(2026, 12, 12, 11, 55, 0, TimeSpan.Zero);

		Assert.Equal("1.2 GiB", Expression.Parse("bytes(1288490189)").Evaluate(scope));
		Assert.Equal("512 B", Expression.Parse("bytes(512)").Evaluate(scope));
		Assert.Equal("3h 12m", Expression.Parse("duration(11520)").Evaluate(scope));
		Assert.Equal("45s", Expression.Parse("duration(45)").Evaluate(scope));
		Assert.Equal("5 min ago", Expression.Parse("ago(started)").Evaluate(scope));
	}

	/// <summary>
	/// <c>trim</c> drops characters from both ends, as the <c>/</c> Docker puts before a container's name.
	/// </summary>
	[Fact]
	public void Evaluate_Trim() {
		Assert.Equal("blog", Expression.Parse("trim('/blog', '/')").Evaluate(new Scope()));
		Assert.Equal("a/b", Expression.Parse("trim('//a/b/', '/')").Evaluate(new Scope()));
		Assert.Null(Expression.Parse("trim(missing, '/')").Evaluate(new Scope()));
	}

	/// <summary>
	/// <c>concat</c> joins values as text, as a widget names a row's menu apart from the row itself.
	/// </summary>
	[Fact]
	public void Evaluate_Concat() {
		Assert.Equal("menu storefront 2", Expression.Parse("concat('menu ', 'storefront', ' ', 2)").Evaluate(new Scope()));
		Assert.Equal("menu ", Expression.Parse("concat('menu ', missing)").Evaluate(new Scope()));
	}

	/// <summary>
	/// <c>count</c> tells how many rows have a value, as a project tells how many of its containers run.
	/// </summary>
	[Fact]
	public void Evaluate_Count() {
		var scope = new Scope();
		scope.Values["rows"] = new List<Object?> {
			new Dictionary<String, Object?> { ["state"] = "running" },
			new Dictionary<String, Object?> { ["state"] = "exited" },
			new Dictionary<String, Object?> { ["state"] = "running" },
		};

		Assert.Equal(2.0, Expression.Parse("count(rows, 'state', 'running')").Evaluate(scope));
		Assert.Equal(0.0, Expression.Parse("count(missing, 'state', 'running')").Evaluate(scope));
		Assert.Equal(3.0, Expression.Parse("count(rows)").Evaluate(scope));
	}

	/// <summary>
	/// <c>rate</c> is the change per second between two samples taken by the same expression, and has no value until
	/// a second sample exists. CPU use from <c>/proc/stat</c> is two such rates.
	/// </summary>
	[Fact]
	public void Evaluate_Rate_PerSecondBetweenSamples() {
		var expression = Expression.Parse("rate(ticks)");
		var samples = new Samples();
		var start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

		var first = expression.Evaluate(ExpressionTests.Sample(samples, start, 1000));
		var second = expression.Evaluate(ExpressionTests.Sample(samples, start.AddSeconds(2), 1300));

		Assert.Null(first);
		Assert.Equal(150.0, second);
	}

	/// <summary>
	/// A counter that went down, after a reset or a wrap, gives no rate rather than a negative one.
	/// </summary>
	[Fact]
	public void Evaluate_Rate_CounterReset_IsNull() {
		var expression = Expression.Parse("rate(ticks)");
		var samples = new Samples();
		var start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

		expression.Evaluate(ExpressionTests.Sample(samples, start, 1000));
		var after = expression.Evaluate(ExpressionTests.Sample(samples, start.AddSeconds(2), 10));

		Assert.Null(after);
	}

	/// <summary>
	/// Two <c>rate</c> calls in one expression keep separate samples, as the CPU formula's two rates must.
	/// </summary>
	[Fact]
	public void Evaluate_TwoRates_KeepTheirOwnSamples() {
		var expression = Expression.Parse("100 * (1 - rate(idle) / rate(total))");
		var samples = new Samples();
		var start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

		var scope = new Scope { Samples = samples, Now = start };
		scope.Values["idle"] = 500.0;
		scope.Values["total"] = 1000.0;
		expression.Evaluate(scope);

		scope = new Scope { Samples = samples, Now = start.AddSeconds(1) };
		scope.Values["idle"] = 575.0;
		scope.Values["total"] = 1100.0;

		Assert.Equal(25.0, expression.Evaluate(scope));
	}

	private static Scope Sample(Samples samples, DateTimeOffset now, Double ticks) {
		var scope = new Scope { Samples = samples, Now = now };
		scope.Values["ticks"] = ticks;
		return scope;
	}
}
