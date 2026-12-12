using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Porthole.Engine.Definitions;
using Porthole.Engine.Expressions;
using Porthole.Engine.Providers;

namespace Porthole.Engine.Widgets;

/// <summary>
/// A widget definition: a tree of kit components and engine elements that renders one output of the shape it accepts.
/// </summary>
public sealed partial class Widget {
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
		WidgetParam[] parameters = [.. root.Elements(param).Select((element) => {
			return new WidgetParam(
				reader.Required(element, "name"),
				reader.Enum<ParamType>(element, "type"),
				reader.Optional(element, "default") ?? String.Empty,
				reader.List(element, "options")
			);
		})];
		return new Widget {
			Name = reader.Required(root, "name"),
			Accepts = reader.Enum<Shape>(root, "accepts"),
			Params = parameters,
			content = Widget.ReadNodes(reader, kit, parameters, root.Nodes().Where((node) => {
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
	/// <param name="context">
	/// The placement's open groups, pins and pending action, and where clicks go; null renders without clicks.
	/// </param>
	/// <returns>
	/// The rendered widget.
	/// </returns>
	public RenderFragment Render(Scope scope, WidgetContext? context = null) {
		ArgumentNullException.ThrowIfNull(scope);

		if (context is not null) {
			scope = Widget.With(Widget.With(scope, "open", context.Open), "pinned", context.Pinned);
		}
		return Widget.Fragment(this.content, scope, context);
	}

	private static RenderFragment Fragment(Node[] nodes, Scope scope, WidgetContext? context) {
		return (builder) => {
			// Every node gets a region of its own, so the sequence numbers inside it never clash with a sibling's.
			foreach (var node in nodes) {
				builder.OpenRegion(0);
				node.Render(builder, scope, context);
				builder.CloseRegion();
			}
		};
	}

	private static Scope With(Scope scope, String name, Object? value) {
		var inner = new Scope { Now = scope.Now, Samples = scope.Samples };
		foreach (var (key, existing) in scope.Values) {
			inner.Values[key] = existing;
		}
		inner.Values[name] = value;
		return inner;
	}

	private static Node[] ReadNodes(Reader reader, KitRegistry kit, WidgetParam[] parameters, IEnumerable<XNode> nodes) {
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
				read.Add(new EachNode(reader.Expression(element, "in"), reader.Required(element, "as"), Widget.ReadNodes(reader, kit, parameters, element.Nodes())));
			} else if (element.Name == Reader.Engine + "Group") {
				read.Add(new GroupNode(
					reader.Expression(element, "in"),
					reader.Expression(element, "by"),
					reader.Required(element, "as"),
					reader.Optional(element, "sort") is null ? null : reader.Expression(element, "sort"),
					Widget.ReadNodes(reader, kit, parameters, element.Nodes())
				));
			} else if (element.Name == Reader.Engine + "If") {
				read.Add(new IfNode(reader.Expression(element, "test"), Widget.ReadNodes(reader, kit, parameters, element.Nodes())));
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
					if (type == typeof(EventCallback) || type == typeof(EventCallback<MouseEventArgs>)) {
						var text = attribute.Value.Trim();
						var binding = text.Length > 1 && text[0] == '{' && text[^1] == '}' ? text[1..^1].Trim() : String.Empty;
						var toggle = Widget.ToggleShape().Match(binding);
						if (toggle.Success) {
							try {
								return new Attribute(parameter, type, null, null) {
									Toggle = Expression.Parse(toggle.Groups["key"].Value),
									Pin = toggle.Groups["verb"].Value == "pin",
								};
							} catch (ExpressionException error) {
								throw reader.Error(attribute, error.Message);
							}
						}
						var setting = Widget.SettingShape().Match(binding);
						if (setting.Success && parameters.Any((candidate) => {
							return candidate.Name == setting.Groups["name"].Value && candidate.Type == ParamType.Action;
						})) {
							return new Attribute(parameter, type, null, null) { Setting = setting.Groups["name"].Value };
						}
						throw reader.Error(attribute, $"{parameter} takes a display action such as {{toggle(group.key)}}, or a param of type action such as {{settings.rowAction}}.");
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
				var confirm = element.Elements(Reader.Engine + "Confirm").FirstOrDefault();
				read.Add(new ComponentNode(
					component.Type,
					attributes,
					[.. fragments.Select((fragment) => {
						return (fragment.Name.LocalName, Widget.ReadNodes(reader, kit, parameters, fragment.Nodes()));
					})],
					fragments.Length > 0 ? [] : Widget.ReadNodes(reader, kit, parameters, element.Nodes().Where((child) => {
						return child != confirm;
					})),
					confirm is null ? null : Widget.ReadNodes(reader, kit, parameters, confirm.Nodes())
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

	[GeneratedRegex(@"^(?<verb>toggle|pin)\((?<key>.+)\)$", RegexOptions.Singleline)]
	private static partial Regex ToggleShape();

	[GeneratedRegex(@"^settings\.(?<name>\w+)$")]
	private static partial Regex SettingShape();

	private abstract class Node {
		public abstract void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context);
	}

	private sealed class TextNode(Template template) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context) {
			builder.AddContent(0, template.Render(scope));
		}
	}

	private sealed class EachNode(Expression items, String name, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context) {
			if (items.Evaluate(scope) is not IEnumerable list || list is String) {
				return;
			}
			foreach (var item in list) {
				builder.OpenRegion(0);
				Widget.Fragment(children, Widget.With(scope, name, item), context)(builder);
				builder.CloseRegion();
			}
		}
	}

	private sealed class GroupNode(Expression items, Expression by, String name, Expression? sort, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context) {
			if (items.Evaluate(scope) is not IEnumerable list || list is String) {
				return;
			}
			var groups = new Dictionary<String, List<Object?>>();
			foreach (var row in list) {
				var key = Values.Text(by.Evaluate(Widget.With(scope, "row", row)), null);
				if (!groups.TryGetValue(key, out var rows)) {
					rows = [];
					groups[key] = rows;
				}
				rows.Add(row);
			}
			var ordered = groups.Select((entry) => {
				var group = new Dictionary<String, Object?> {
					["key"] = entry.Key,
					["rows"] = entry.Value,
					["count"] = (Double)entry.Value.Count,
					["open"] = context?.IsOpen(entry.Key) ?? false,
				};
				return (Key: entry.Key, Group: group, Sort: sort?.Evaluate(Widget.With(scope, name, group)));
			}).OrderBy((entry) => {
				return entry.Sort;
			}, Comparer<Object?>.Create((left, right) => {
				return Values.Number(left) is Double a && Values.Number(right) is Double b
					? a.CompareTo(b)
					: StringComparer.OrdinalIgnoreCase.Compare(Values.Text(left, null), Values.Text(right, null));
			})).ThenBy((entry) => {
				return entry.Key;
			}, StringComparer.OrdinalIgnoreCase);
			foreach (var entry in ordered) {
				builder.OpenRegion(0);
				Widget.Fragment(children, Widget.With(scope, name, entry.Group), context)(builder);
				builder.CloseRegion();
			}
		}
	}

	private sealed class IfNode(Expression test, Node[] children) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context) {
			if (Values.Truth(test.Evaluate(scope))) {
				Widget.Fragment(children, scope, context)(builder);
			}
		}
	}

	private sealed class ComponentNode(Type type, Attribute[] attributes, (String Name, Node[] Nodes)[] fragments, Node[] children, Node[]? confirm) : Node {
		public override void Render(RenderTreeBuilder builder, Scope scope, WidgetContext? context) {
			var parameters = new Dictionary<String, Object?>();
			var confirming = default(String);
			foreach (var attribute in attributes) {
				if (attribute.Toggle is not null || attribute.Setting is not null) {
					if (context is null) {
						continue;
					}
					Func<Task> click;
					if (attribute.Toggle is not null) {
						var key = Values.Text(attribute.Toggle.Evaluate(scope), null);
						var pin = attribute.Pin;
						click = () => {
							if (pin) {
								context.Pin(key);
							} else {
								context.Toggle(key);
							}
							return Task.CompletedTask;
						};
					} else {
						var text = Values.Text((scope.Values.GetValueOrDefault("settings") as IReadOnlyDictionary<String, Object?>)?.GetValueOrDefault(attribute.Setting!), null);
						if (String.IsNullOrWhiteSpace(text)) {
							continue;
						}
						var call = ActionCall.Parse(text);
						var arguments = call.Arguments.ToDictionary((argument) => {
							return argument.Key;
						}, (argument) => {
							return Values.Text(argument.Value.Evaluate(scope), null);
						});
						var key = $"{text}|{String.Join("|", arguments.Values)}";
						if (context.Confirming(DateTimeOffset.UtcNow) == key) {
							confirming = call.Action;
						}
						click = () => {
							return context.Run(call, arguments, key);
						};
					}
					parameters[attribute.Name] = attribute.Type == typeof(EventCallback)
						? EventCallback.Factory.Create(context.Receiver, click)
						: EventCallback.Factory.Create<MouseEventArgs>(context.Receiver, click);
					continue;
				}
				parameters[attribute.Name] = attribute.Template is null ? attribute.Constant : Widget.Convert(attribute.Template.Evaluate(scope), attribute.Type);
			}
			foreach (var (name, nodes) in fragments) {
				parameters[name] = Widget.Fragment(nodes, scope, context);
			}
			if (confirming is not null) {
				// A class the theme can style, so the waiting button looks as dangerous as it is.
				parameters["Class"] = $"{parameters.GetValueOrDefault("Class")} is-confirming".TrimStart();
				parameters["ChildContent"] = confirm is not null
					? Widget.Fragment(confirm, scope, context)
					: (RenderFragment)((asking) => {
						asking.AddContent(0, $"Tap again to {confirming}");
					});
			} else if (children.Length > 0) {
				parameters["ChildContent"] = Widget.Fragment(children, scope, context);
			}
			builder.OpenComponent<DynamicComponent>(0);
			builder.AddComponentParameter(1, nameof(DynamicComponent.Type), type);
			builder.AddComponentParameter(2, nameof(DynamicComponent.Parameters), parameters);
			builder.CloseComponent();
		}
	}

	private sealed record Attribute(String Name, Type Type, Template? Template, Object? Constant) {
		public Expression? Toggle { get; init; }

		public Boolean Pin { get; init; }

		public String? Setting { get; init; }
	}
}
