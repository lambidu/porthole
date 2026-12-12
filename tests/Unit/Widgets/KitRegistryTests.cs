using Blazorify.Bootstrap;
using Blazorify.Charts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Porthole.Engine.Widgets;

namespace Porthole.Tests.Unit.Widgets;

/// <summary>
/// The kit registry exposing only the components and parameters a widget can use safely.
/// </summary>
public sealed class KitRegistryTests {
	private static readonly KitRegistry Registry = new KitRegistry([typeof(BuiCard).Assembly, typeof(Sparkline).Assembly]);

	/// <summary>
	/// Display components are there with their text, number, boolean and enum parameters and their content.
	/// </summary>
	[Fact]
	public void Components_IncludeDisplayComponents_WithSafeParameters() {
		var card = KitRegistryTests.Registry.Components["BuiCard"];
		var sparkline = KitRegistryTests.Registry.Components["Sparkline"];

		Assert.Equal(typeof(BuiCard), card.Type);
		Assert.Equal(typeof(RenderFragment), card.Parameters["ChildContent"]);
		Assert.Equal(typeof(String), card.Parameters["Class"]);
		Assert.Equal(typeof(Double?), sparkline.Parameters["Max"]);
		Assert.Equal(typeof(Curve), sparkline.Parameters["Curve"]);
	}

	/// <summary>
	/// Nothing that takes a URL, raw markup, style, an element name or unmatched attributes is exposed.
	/// </summary>
	[Theory]
	[InlineData("BuiLink", "Href")]
	[InlineData("BuiCard", "Style")]
	[InlineData("BuiCard", "AdditionalAttributes")]
	[InlineData("BuiCard", "Tag")]
	[InlineData("Sparkline", "AnimationDuration")]
	[InlineData("Sparkline", "Values")]
	public void Parameters_ExcludeUnsafeOnes(String component, String parameter) {
		Assert.DoesNotContain(parameter, KitRegistryTests.Registry.Components[component].Parameters.Keys);
	}

	/// <summary>
	/// A click can be set to an action; a callback that carries a value cannot.
	/// </summary>
	[Fact]
	public void Parameters_AllowClicksOnly() {
		Assert.Equal(typeof(EventCallback<MouseEventArgs>), KitRegistryTests.Registry.Components["BuiButton"].Parameters["OnClick"]);
		Assert.DoesNotContain("OnShow", KitRegistryTests.Registry.Components["BuiModal"].Parameters.Keys);
	}

	/// <summary>
	/// Generic components and the kit's own inputs are not available to widgets.
	/// </summary>
	[Fact]
	public void Components_ExcludeGenericsAndInputs() {
		Assert.DoesNotContain(KitRegistryTests.Registry.Components.Values, (component) => {
			return component.Type.IsGenericTypeDefinition;
		});
		Assert.DoesNotContain("BuiFormSwitch", KitRegistryTests.Registry.Components.Keys);
		Assert.DoesNotContain("BuiFormInputText", KitRegistryTests.Registry.Components.Keys);
	}
}
