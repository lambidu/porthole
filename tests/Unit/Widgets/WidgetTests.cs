using Blazorify.Bootstrap;
using Blazorify.Charts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Porthole.Engine.Definitions;
using Porthole.Engine.Expressions;
using Porthole.Engine.Providers;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Widgets;

/// <summary>
/// Reading a widget definition against the kit, and rendering it over an output's data.
/// </summary>
public sealed class WidgetTests {
	private static readonly KitRegistry Kit = new KitRegistry([typeof(BuiCard).Assembly, typeof(Sparkline).Assembly]);

	/// <summary>
	/// The widget's name, accepted shape and params are read, each param with its type and default.
	/// </summary>
	[Fact]
	public void Parse_ReadsNameShapeAndParams() {
		var widget = WidgetTests.Parse("""
			<Widget name="number" accepts="Metric">
				<p:Param name="title" type="text" default="CPU" />
				<p:Param name="size" type="choice" default="large" options="small,large" />
				<BuiText>{value}</BuiText>
			</Widget>
			""");

		Assert.Equal("number", widget.Name);
		Assert.Equal(Shape.Metric, widget.Accepts);
		Assert.Equal(["title", "size"], widget.Params.Select((param) => {
			return param.Name;
		}));
		Assert.Equal(ParamType.Choice, widget.Params[1].Type);
		Assert.Equal("CPU", widget.Params[0].Default);
		Assert.Equal(["small", "large"], widget.Params[1].Options);
	}

	/// <summary>
	/// An element that is not an allowed kit component fails on its line.
	/// </summary>
	[Fact]
	public void Parse_UnknownComponent_FailsOnItsLine() {
		var error = Assert.Throws<DefinitionException>(() => {
			WidgetTests.Parse("""
				<Widget name="w" accepts="Metric">
					<BuiNope />
				</Widget>
				""");
		});

		Assert.Equal(2, error.Line);
		Assert.Contains("BuiNope", error.Message);
	}

	/// <summary>
	/// A parameter the kit registry does not expose cannot be set.
	/// </summary>
	[Fact]
	public void Parse_ExcludedParameter_Fails() {
		var error = Assert.Throws<DefinitionException>(() => {
			WidgetTests.Parse("""<Widget name="w" accepts="Metric"><BuiCard Style="color: red" /></Widget>""");
		});

		Assert.Contains("Style", error.Message);
	}

	/// <summary>
	/// A constant that does not convert to its parameter's type fails when the file is read, not when it renders.
	/// </summary>
	[Fact]
	public void Parse_ConstantOfWrongType_Fails() {
		var error = Assert.Throws<DefinitionException>(() => {
			WidgetTests.Parse("""<Widget name="w" accepts="Metric"><BuiBadge Variant="Purple">x</BuiBadge></Widget>""");
		});

		Assert.Contains("Purple", error.Message);
	}

	/// <summary>
	/// Once a named fragment is used, loose content is an error: it must be written out as <c>ChildContent</c>.
	/// </summary>
	[Fact]
	public void Parse_NamedFragmentBesideLooseContent_Fails() {
		var error = Assert.Throws<DefinitionException>(() => {
			WidgetTests.Parse("""<Widget name="w" accepts="Metric"><BuiNavbar><Brand>x</Brand>loose</BuiNavbar></Widget>""");
		});

		Assert.Contains("ChildContent", error.Message);
	}

	/// <summary>
	/// Bindings read the output's fields and format them.
	/// </summary>
	[Fact]
	public async Task Render_BindsOutputFields() {
		var html = await WidgetTests.Render("""<Widget name="w" accepts="Metric"><BuiText>{value:0} {unit}</BuiText></Widget>""", 42.4);

		Assert.Contains(">42 %<", html);
	}

	/// <summary>
	/// An attribute bound to an expression is converted to its parameter's type, here an enum.
	/// </summary>
	[Fact]
	public async Task Render_ConvertsBoundAttribute() {
		var html = await WidgetTests.Render("""
			<Widget name="w" accepts="Metric">
				<BuiBadge Variant="{value > 80 ? 'Danger' : 'Success'}">hot</BuiBadge>
			</Widget>
			""", 90);

		Assert.Contains("text-bg-danger", html);
	}

	/// <summary>
	/// <c>p:Each</c> repeats its children for every item, each able to read the current one.
	/// </summary>
	[Fact]
	public async Task Render_Each_RepeatsChildren() {
		var html = await WidgetTests.Render("""
			<Widget name="w" accepts="Metric">
				<p:Each in="history" as="sample"><BuiText>[{sample}]</BuiText></p:Each>
			</Widget>
			""", 3);

		Assert.Contains("[1]", html);
		Assert.Contains("[2]", html);
		Assert.Contains("[3]", html);
	}

	/// <summary>
	/// <c>p:If</c> shows its children only while its condition holds.
	/// </summary>
	[Theory]
	[InlineData(60, true)]
	[InlineData(10, false)]
	public async Task Render_If_ShowsChildrenWhenTrue(Double value, Boolean shown) {
		var html = await WidgetTests.Render("""
			<Widget name="w" accepts="Metric">
				<p:If test="value > 50"><BuiText>hot</BuiText></p:If>
			</Widget>
			""", value);

		Assert.Equal(shown, html.Contains(">hot<"));
	}

	/// <summary>
	/// A child element named after a fragment parameter fills that fragment.
	/// </summary>
	[Fact]
	public async Task Render_NamedFragment_FillsIt() {
		var html = await WidgetTests.Render("""
			<Widget name="w" accepts="Metric">
				<BuiNavbar><Brand>Porthole</Brand><ChildContent>menu</ChildContent></BuiNavbar>
			</Widget>
			""", 1);

		Assert.Matches("navbar-brand\">\\s*Porthole", html);
	}

	/// <summary>
	/// A provider's data is text, never markup.
	/// </summary>
	[Fact]
	public async Task Render_ProviderText_IsEncoded() {
		var html = await WidgetTests.Render("""<Widget name="w" accepts="Metric"><BuiText>{unit}</BuiText></Widget>""", 1, "<b>x</b>");

		Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
		Assert.DoesNotContain("<b>", html);
	}

	/// <summary>
	/// <c>p:Group</c> repeats its children for every group of rows sharing a value, with the group's key and count.
	/// </summary>
	[Fact]
	public async Task Render_Group_GroupsRowsWithCounts() {
		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Group in="rows" by="row.project ?? 'other'" as="group"><BuiText>[{group.key}:{group.count}]</BuiText></p:Group>
			</Widget>
			""", null);

		Assert.Contains("[storefront:2]", html);
		Assert.Contains("[other:1]", html);
	}

	/// <summary>
	/// A group is closed until the placement opens it; an open one lists its rows.
	/// </summary>
	[Fact]
	public async Task Render_Group_OpenListsItsRows() {
		var context = new WidgetContext(new Object());
		context.Toggle("storefront");

		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Group in="rows" by="row.project ?? 'other'" as="group">
					<p:If test="group.open"><p:Each in="group.rows" as="row"><BuiText>[{row.name}]</BuiText></p:Each></p:If>
				</p:Group>
			</Widget>
			""", context);

		Assert.Contains("[blog]", html);
		Assert.Contains("[shop]", html);
		Assert.DoesNotContain("[solo]", html);
	}

	/// <summary>
	/// What the placement has opened is in the data context as <c>open</c>, so a row can show its own menu.
	/// </summary>
	[Fact]
	public async Task Render_OpenKeys_AreInDataContext() {
		var context = new WidgetContext(new Object());
		context.Toggle("menu b2");

		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Each in="rows" as="row"><p:If test="open[concat('menu ', row.id)]"><BuiText>[menu {row.name}]</BuiText></p:If></p:Each>
			</Widget>
			""", context);

		Assert.Contains("[menu shop]", html);
		Assert.DoesNotContain("[menu blog]", html);
	}

	/// <summary>
	/// <c>p:Group</c>'s <c>sort</c> orders the groups by its value, and by key among equals.
	/// </summary>
	[Fact]
	public async Task Render_GroupSort_OrdersBySortThenKey() {
		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Group in="rows" by="row.project ?? 'other'" as="group" sort="group.key == 'other' ? 0 : 1"><BuiText>[{group.key}]</BuiText></p:Group>
			</Widget>
			""", null);

		Assert.True(html.IndexOf("[other]", StringComparison.Ordinal) < html.IndexOf("[storefront]", StringComparison.Ordinal), html);
	}

	/// <summary>
	/// What the placement has pinned is in the data context as <c>pinned</c>, where a group's sort can read it.
	/// </summary>
	[Fact]
	public async Task Render_PinnedKeys_AreInDataContext() {
		var context = new WidgetContext(new Object());
		context.Restore(["other"]);

		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Group in="rows" by="row.project ?? 'other'" as="group" sort="pinned[group.key] ? 0 : 1"><BuiText>[{group.key}:{pinned[group.key] ? 'pinned' : 'free'}]</BuiText></p:Group>
			</Widget>
			""", context);

		Assert.Contains("[other:pinned]", html);
		Assert.Contains("[storefront:free]", html);
		Assert.True(html.IndexOf("[other", StringComparison.Ordinal) < html.IndexOf("[storefront", StringComparison.Ordinal), html);
	}

	/// <summary>
	/// A click can pin a key, as it can toggle one.
	/// </summary>
	[Fact]
	public void Parse_PinClick_IsADisplayAction() {
		var widget = WidgetTests.Parse("""
			<Widget name="w" accepts="Table">
				<p:Group in="rows" by="row.project" as="group"><BuiButton OnClick="{pin(group.key)}">Pin</BuiButton></p:Group>
			</Widget>
			""");

		Assert.Equal("w", widget.Name);
	}

	/// <summary>
	/// The button of a destructive action waiting for its second tap says so, in place of its own content.
	/// </summary>
	[Fact]
	public async Task Render_ConfirmingAction_AsksForSecondTap() {
		var context = new WidgetContext(new Object());
		context.Tap("docker.stop(container: row.id)|a1", true, DateTimeOffset.Now);

		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Param name="stop" type="action" />
				<p:Each in="rows" as="row"><BuiButton OnClick="{settings.stop}">Stop {row.name}</BuiButton></p:Each>
			</Widget>
			""", context);

		Assert.Contains("Tap again to stop", html);
		Assert.Matches("class=\"[^\"]*is-confirming[^\"]*\">\\s*Tap again to stop", html);
		Assert.Contains("Stop shop", html);
		Assert.DoesNotContain("Stop blog", html);
	}

	/// <summary>
	/// A button's <c>p:Confirm</c> is what it says while waiting for the second tap, and nothing before.
	/// </summary>
	[Fact]
	public async Task Render_ConfirmingWithConfirm_ShowsItsContent() {
		var context = new WidgetContext(new Object());
		context.Tap("docker.stop(container: row.id)|a1", true, DateTimeOffset.Now);

		var html = await WidgetTests.RenderTable("""
			<Widget name="w" accepts="Table">
				<p:Param name="stop" type="action" />
				<p:Each in="rows" as="row"><BuiButton OnClick="{settings.stop}">[{row.name}]<p:Confirm>Stop {row.name}? Tap again</p:Confirm></BuiButton></p:Each>
			</Widget>
			""", context);

		Assert.Contains("Stop blog? Tap again", html);
		Assert.DoesNotContain("Stop shop?", html);
		Assert.DoesNotContain("Tap again to stop", html);
		Assert.DoesNotContain("[blog]", html);
		Assert.Contains("[shop]", html);
	}

	/// <summary>
	/// A click is set to a display action or to an action param, nothing else.
	/// </summary>
	[Theory]
	[InlineData("{settings.title}")]
	[InlineData("{row.id}")]
	[InlineData("plain")]
	public void Parse_ClickNotAnAction_Fails(String click) {
		var error = Assert.Throws<DefinitionException>(() => {
			WidgetTests.Parse($"""
				<Widget name="w" accepts="Table">
					<p:Param name="title" type="text" />
					<BuiButton OnClick="{click}">x</BuiButton>
				</Widget>
				""");
		});

		Assert.Contains("OnClick", error.Message);
	}

	private static async Task<String> RenderTable(String xml, WidgetContext? context) {
		var widget = WidgetTests.Parse(xml);
		var scope = new Scope();
		scope.Values["rows"] = new List<Object?> {
			new Dictionary<String, Object?> { ["id"] = "a1", ["name"] = "blog", ["project"] = "storefront" },
			new Dictionary<String, Object?> { ["id"] = "b2", ["name"] = "shop", ["project"] = "storefront" },
			new Dictionary<String, Object?> { ["id"] = "c3", ["name"] = "solo", ["project"] = null },
		};
		scope.Values["settings"] = new Dictionary<String, Object?> { ["stop"] = "docker.stop(container: row.id)" };
		await using (var renderer = new HtmlRenderer(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance)) {
			return await renderer.Dispatcher.InvokeAsync(async () => {
				var output = await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<String, Object?> {
					[nameof(Host.Content)] = widget.Render(scope, context),
				}));
				return output.ToHtmlString();
			});
		}
	}

	private static Widget Parse(String xml) {
		return Widget.Parse(xml, "w.xml", WidgetTests.Kit);
	}

	private static async Task<String> Render(String xml, Double value, String unit = "%") {
		var widget = WidgetTests.Parse(xml);
		var scope = new Scope();
		scope.Values["value"] = value;
		scope.Values["unit"] = unit;
		scope.Values["max"] = 100.0;
		scope.Values["history"] = new List<Object?> { 1.0, 2.0, 3.0 };
		await using (var renderer = new HtmlRenderer(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance)) {
			return await renderer.Dispatcher.InvokeAsync(async () => {
				var output = await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<String, Object?> {
					[nameof(Host.Content)] = widget.Render(scope),
				}));
				return output.ToHtmlString();
			});
		}
	}

	private sealed class Host : ComponentBase {

		[Parameter]
		public RenderFragment? Content { get; set; }

		protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) {
			builder.AddContent(0, this.Content);
		}
	}
}
