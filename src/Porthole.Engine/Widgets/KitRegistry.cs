using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Porthole.Engine.Widgets;

/// <summary>
/// The kit components and parameters widgets may use, collected once from the kit's assemblies.
/// </summary>
public sealed class KitRegistry {

	// A widget comes from a file, possibly someone else's: nothing it sets may load a URL, inject style or choose
	// the element that is rendered (a Tag of "script" or "iframe"). Markup and captured attributes never pass the
	// type check.
	private static readonly HashSet<String> ExcludedNames = ["Href", "Src", "Style", "Tag"];

	private static readonly HashSet<Type> AllowedTypes = [
		typeof(String),
		typeof(Boolean),
		typeof(Byte),
		typeof(Int16),
		typeof(Int32),
		typeof(Int64),
		typeof(Single),
		typeof(Double),
		typeof(Decimal),
		typeof(RenderFragment),
		typeof(EventCallback),
		typeof(EventCallback<MouseEventArgs>),
	];

	/// <summary>
	/// Collects the allowed components of the given assemblies.
	/// </summary>
	/// <param name="assemblies">
	/// The kit's assemblies.
	/// </param>
	public KitRegistry(IEnumerable<Assembly> assemblies) {
		ArgumentNullException.ThrowIfNull(assemblies);

		var components = new Dictionary<String, KitComponent>();
		foreach (var type in assemblies.SelectMany((assembly) => {
			return assembly.GetExportedTypes();
		})) {
			if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(IComponent).IsAssignableFrom(type)) {
				continue;
			}
			var parameters = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where((property) => {
				return property.GetCustomAttribute<ParameterAttribute>() is not null;
			}).ToArray();
			// The kit's own inputs: they would edit a value nothing on the Display can keep.
			if (parameters.Any((property) => {
				return property.Name == "ValueChanged";
			})) {
				continue;
			}
			components[type.Name] = new KitComponent(type, parameters.Where((property) => {
				if (KitRegistry.ExcludedNames.Contains(property.Name)) {
					return false;
				}
				var parameterType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
				return parameterType.IsEnum || KitRegistry.AllowedTypes.Contains(parameterType);
			}).ToDictionary((property) => {
				return property.Name;
			}, (property) => {
				return property.PropertyType;
			}));
		}
		this.Components = components;
	}

	/// <summary>
	/// The allowed components, by type name.
	/// </summary>
	public IReadOnlyDictionary<String, KitComponent> Components { get; }
}
