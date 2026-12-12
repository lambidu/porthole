using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Widgets;

/// <summary>
/// What one placement remembers between taps: open groups and a destructive action waiting for its second tap.
/// </summary>
public sealed class WidgetContextTests {
	private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

	/// <summary>
	/// A safe action runs on the first tap.
	/// </summary>
	[Fact]
	public void Tap_SafeAction_Runs() {
		var context = new WidgetContext(new Object());

		Assert.True(context.Tap("start a1", false, WidgetContextTests.Start));
	}

	/// <summary>
	/// A destructive action asks for a second tap, and runs only if it comes within 3 s.
	/// </summary>
	[Fact]
	public void Tap_DestructiveAction_RunsOnSecondTapOnly() {
		var context = new WidgetContext(new Object());

		Assert.False(context.Tap("stop a1", true, WidgetContextTests.Start));
		Assert.Equal("stop a1", context.Confirming(WidgetContextTests.Start.AddSeconds(1)));
		Assert.True(context.Tap("stop a1", true, WidgetContextTests.Start.AddSeconds(2)));
		Assert.Null(context.Confirming(WidgetContextTests.Start.AddSeconds(2)));
	}

	/// <summary>
	/// A second tap after the 3 s have passed only asks again.
	/// </summary>
	[Fact]
	public void Tap_DestructiveAction_ExpiresAfterThreeSeconds() {
		var context = new WidgetContext(new Object());
		context.Tap("stop a1", true, WidgetContextTests.Start);

		Assert.Null(context.Confirming(WidgetContextTests.Start.AddSeconds(4)));
		Assert.False(context.Tap("stop a1", true, WidgetContextTests.Start.AddSeconds(4)));
	}

	/// <summary>
	/// A second tap on another element does not confirm the first one.
	/// </summary>
	[Fact]
	public void Tap_OtherDestructiveAction_DoesNotConfirm() {
		var context = new WidgetContext(new Object());
		context.Tap("stop a1", true, WidgetContextTests.Start);

		Assert.False(context.Tap("stop b2", true, WidgetContextTests.Start.AddSeconds(1)));
		Assert.Equal("stop b2", context.Confirming(WidgetContextTests.Start.AddSeconds(1)));
	}

	/// <summary>
	/// Toggling a group opens it, and toggling it again closes it.
	/// </summary>
	[Fact]
	public void Toggle_OpensAndCloses() {
		var context = new WidgetContext(new Object());

		context.Toggle("storefront");
		Assert.True(context.IsOpen("storefront"));
		context.Toggle("storefront");
		Assert.False(context.IsOpen("storefront"));
	}
}
