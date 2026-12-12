using Porthole.Engine.Expressions;

namespace Porthole.Tests.Unit.Expressions;

/// <summary>
/// Text with <c>{...}</c> bindings, as widgets write their labels.
/// </summary>
public sealed class TemplateTests {

	/// <summary>
	/// A binding's format follows a colon and uses the invariant culture, so a value reads the same on every PC.
	/// </summary>
	[Fact]
	public void Render_Format_IsInvariant() {
		var scope = new Scope();
		scope.Values["value"] = 1234.5678;
		scope.Values["unit"] = "%";

		Assert.Equal("1234.6 %", Template.Parse("{value:0.0} {unit}").Render(scope));
	}

	/// <summary>
	/// Times format with the PC's clock, the only clock the Display trusts.
	/// </summary>
	[Fact]
	public void Render_Now_FormatsTime() {
		var scope = new Scope { Now = new DateTimeOffset(2026, 12, 12, 14, 5, 9, TimeSpan.Zero) };

		Assert.Equal("Now 14:05", Template.Parse("Now {now:HH:mm}").Render(scope));
	}

	/// <summary>
	/// A missing value renders as nothing, not as the word "null".
	/// </summary>
	[Fact]
	public void Render_Missing_IsEmpty() {
		Assert.Equal("[]", Template.Parse("[{value}]").Render(new Scope()));
	}

	/// <summary>
	/// Text without bindings is constant, which the renderer uses to convert an attribute once.
	/// </summary>
	[Theory]
	[InlineData("Large", true)]
	[InlineData("{value}", false)]
	public void Parse_IsConstant(String text, Boolean expected) {
		Assert.Equal(expected, Template.Parse(text).IsConstant);
	}

	/// <summary>
	/// A template that is one binding and nothing else keeps the value's type, so <c>Value="{value}"</c> hands a
	/// number to a component, not text.
	/// </summary>
	[Fact]
	public void Evaluate_SingleBinding_KeepsType() {
		var scope = new Scope();
		scope.Values["value"] = 42.0;

		Assert.Equal(42.0, Template.Parse("{value}").Evaluate(scope));
	}
}
