using System.Collections;
using System.Globalization;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Porthole.Engine.Definitions;
using Porthole.Engine.Expressions;
using Porthole.Engine.Providers;

namespace Porthole.Engine.Widgets;

/// <summary>
/// A widget definition: a tree of kit components and engine elements that renders one output of the shape it accepts.
/// </summary>
public sealed class Widget {
	private Node[] content = [];

	/// <summary>
	/// The widget's name, which placements use.
	/// </summary>
	public String Name { get; private init; } = String.Empty;

	/// <summary>
	/// The shape of output it renders.
	/// </summary>
	public Shape Accepts { get; private init; }

	/// <summary>
	/// The settings it declares.
	/// </summary>
	public IReadOnlyList<WidgetParam> Params { get; private init; } = [];

	/// <summary>
	/// Reads a widget definition, checking every element and attribute against the kit.
	/// </summary>
	/// <param name="xml">
	/// The file's content.
	/// </param>
	/// <param name="file">
	/// The file's name, for errors.
	/// </param>
	/// <param name="kit">
	/// The components and parameters a widget may use.
	/// </param>
	/// <returns>
	/// The widget.
	/// </returns>
	/// <exception cref="DefinitionException">
	/// The file is malformed, or uses something the kit does not allow.
	/// </exception>
	public static Widget Parse(String xml, String file, KitRegistry kit) {
		ArgumentNullException.ThrowIfNull(xml);
		ArgumentNullException.ThrowIfNull(file);
		ArgumentNullException.ThrowIfNull(kit);

		var reader = new Reader(file);
		var root = reader.Root(xml, "Widget");
		var param = Reader.Engine + "Param";
		return new Widget {
			Name = reader.Required(root, "name"),
			Accepts = reader.Enum<Shape>(root, "accepts"),
			Params = [.. root.Elements(param).Select((element) => {
				return new WidgetParam(
					reader.Required(element, "name"),
					reader.Enum<ParamType>(element, "type"),
					reader.Optional(element, "default") ?? String.Empty,
					reader.List(element, "options")
				);
			})],
			content = Widget.ReadNodes(reader, kit, root.Nodes().Where((node) => {
				return node is not XElement element || element.Name != param;
			})),
		};
	}

	/// <summary>
	/// Renders the widget over a data context.
	/// </summary>
	/// <param name="scope">
	/// The data context: the output's fields, <c>settings</c> and <c>now</c>.
	/// </param>
	/// <returns>
	/// The rendered widget.
	/// </returns>
	public RenderFragment Render(Scope scope) {
		ArgumentNullException.ThrowIfNull(scope);

		return Widget.Fragment(this.content, scope);
	}

	private static RenderFragment Fragment(Node[] nodes, Scope scope) {
		return (builder) => {
			// Every node gets a region of its own, so the sequence numbers inside it never clash with a sibling's.
			foreach (var node in nodes) {
				builder.OpenRegion(0);
				node.Render(builder, scope);
				builder.CloseRegion();
			}
		};
	}

	private static Node[] ReadNodes(Reader reader, KitRegistry kit, IEnumerable<XNode> nodes) {
		var read = new List<Node>();
		foreach (var node in nodes) {
			if (node is XText text) {
				if (!String.IsNullOrWhiteSpace(text.Value)) {
					read.Add(new TextNode(reader.Template(text, text.Value)));
				}
				continue;
			}
			if (node is not XElement element) {
				continue;
			}
			if (element.Name == Reader.Engine + "Each") {
				read.Add(new EachNode(reader.Expression(element, "in"), reader.Required(element, "as"), Widget.ReadNodes(reader, kit, element.Nodes())));
			} else if (element.Name == Reader.Engine + "If") {
				read.Add(new IfNode(reader.Expression(element, "test"), Widget.ReadNodes(reader, kit, element.Nodes())));
			} else if (element.Name.Namespace == Reader.Engine) {
				throw reader.Error(element, $"<p:{element.Name.LocalName}> is not an engine element here.");
			} else {
				var name = element.Name.LocalName;
				if (!kit.Components.TryGetValue(name, out var component)) {
					throw reader.Error(element, $"There is no kit component <{name}> a widget may use.");
				}
				var attributes = element.Attributes().Where((attribute) => {
					return !attribute.IsNamespaceDeclaration;
				}).Select((attribute) => {
					var parameter = attribute.Name.LocalName;
					if (!component.Parameters.TryGetValue(parameter, out var type)) {
						throw reader.Error(attribute, $"<{name}> has no parameter '{parameter}' a widget may set.");
					}
					if (type == typeof(RenderFragment)) {
						throw reader.Error(attribute, $"'{parameter}' is content: write it as a child element <{parameter}>.");
					}
					if (type == typeof(EventCallback) || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>)) {
						throw reader.Error(attribute, $"'{parameter}' runs an action, and actions are not available yet.");
					}
					var template = reader.Template(attribute, attribute.Value);
					if (!template.IsConstant) {
						return new Attribute(parameter, type, template, null);
					}
					try {
						return new Attribute(parameter, type, null, Widget.Convert(template.Evaluate(new Scope()), type));
					} catch (FormatException error) {
						throw reader.Error(attribute, $"'{parameter}': {error.Message}");
					}
				}).ToArray();
				// A child element named after one of the component's fragments fills it, as in Razor; the parameter wins
				// over a kit component of the same name.
				var fragments = element.Elements().Where((child) => {
					return child.Name.Namespace == XNamespace.None && component.Parameters.TryGetValue(child.Name.LocalName, out var type) && type == typeof(RenderFragment);
				}).ToArray();
				if (fragments.Length > 0 && element.Nodes().Except(fragments).Any((node) => {
					return node is XElement || (node is XText loose && !String.IsNullOrWhiteSpace(loose.Value));
				})) {
					throw reader.Error(element, $"<{name}> uses a named fragment, so its other content must be written out as <ChildContent> too.");
				}
				read.Add(new ComponentNode(
					component.Type,
					attributes,
					[.. fragments.Select((fragment) => {
						return (fragment.Name.LocalName, Widget.ReadNodes(reader, kit, fragment.Nodes()));
					})],
					fragments.Length > 0 ? [] : Widget.ReadNodes(reader, kit, element.Nodes())
				));
			}
		}
		return [.. read];
	}

	private static Object? Convert(Object? value, Type type) {
		var target = Nullable.GetUnderlyingType(type) ?? type;
		if (value is null) {
			if (target != type || !type.IsValueType) {
				return null;
			}
			throw new FormatException($"a value is needed, as a {target.Name}.");
		}
		if (target == typeof(String)) {
			return Values.Text(value, null);
		}
		if (target == typeof(Boolean)) {
			return Values.Truth(value);
		}
		if (target.IsEnum) {
			var text = Values.Text(value, null);
			if (!Enum.TryParse(target, text, true, out var parsed) || !Enum.IsDefined(target, parsed) || Char.IsDigit(text[0])) {
				throw new FormatException($"'{text}' is not one of {String.Join(", ", Enum.GetNames(target))}.");
			}
			return parsed;
		}
		var number = Values.Number(value);
		if (number is null) {
			throw new FormatException($"'{Values.Text(value, null)}' is not a number.");
		}
		return System.Convert.ChangeType(number.Value, target, CultureInfo.InvariantCulture);
	}

	private abstract class Node {
		public abstract void Render(RenderTreeBuilder builder, Scope scope);
	}

	private sealed class TextNode(Template template) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope) {
			builder.AddContent(0, template.Render(scope));
		}
	}

	private sealed class EachNode(Expression items, String name, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope) {
			if (items.Evaluate(scope) is not IEnumerable list || list is String) {
				return;
			}
			foreach (var item in list) {
				var itemScope = new Scope { Now = scope.Now, Samples = scope.Samples };
				foreach (var (key, value) in scope.Values) {
					itemScope.Values[key] = value;
				}
				itemScope.Values[name] = item;
				builder.OpenRegion(0);
				Widget.Fragment(children, itemScope)(builder);
				builder.CloseRegion();
			}
		}
	}

	private sealed class IfNode(Expression test, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope) {
			if (Values.Truth(test.Evaluate(scope))) {
				Widget.Fragment(children, scope)(builder);
			}
		}
	}

	private sealed class ComponentNode(Type type, Attribute[] attributes, (String Name, Node[] Nodes)[] fragments, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope) {
			var parameters = new Dictionary<String, Object?>();
			foreach (var attribute in attributes) {
				parameters[attribute.Name] = attribute.Template is null ? attribute.Constant : Widget.Convert(attribute.Template.Evaluate(scope), attribute.Type);
			}
			foreach (var (name, nodes) in fragments) {
				parameters[name] = Widget.Fragment(nodes, scope);
			}
			if (children.Length > 0) {
				parameters["ChildContent"] = Widget.Fragment(children, scope);
			}
			builder.OpenComponent<DynamicComponent>(0);
			builder.AddComponentParameter(1, nameof(DynamicComponent.Type), type);
			builder.AddComponentParameter(2, nameof(DynamicComponent.Parameters), parameters);
			builder.CloseComponent();
		}
	}

	private sealed record Attribute(String Name, Type Type, Template? Template, Object? Constant);
}
