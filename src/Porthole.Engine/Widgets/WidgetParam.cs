namespace Porthole.Engine.Widgets;

/// <summary>
/// A setting a widget declares, which each placement fills in.
/// </summary>
/// <param name="Name">
/// The param's name, read as <c>settings.name</c>.
/// </param>
/// <param name="Type">
/// Its type.
/// </param>
/// <param name="Default">
/// The value a placement that does not set it gets.
/// </param>
/// <param name="Options">
/// A <see cref="ParamType.Choice" />'s options.
/// </param>
public sealed record WidgetParam(String Name, ParamType Type, String Default, String[] Options);
