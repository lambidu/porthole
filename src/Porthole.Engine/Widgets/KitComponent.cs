namespace Porthole.Engine.Widgets;

/// <summary>
/// A kit component a widget may use, with the parameters it may set.
/// </summary>
/// <param name="Type">
/// The component's type.
/// </param>
/// <param name="Parameters">
/// The parameters a widget may set, by name, with their types.
/// </param>
public sealed record KitComponent(Type Type, IReadOnlyDictionary<String, Type> Parameters);
