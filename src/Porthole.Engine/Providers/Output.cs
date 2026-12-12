namespace Porthole.Engine.Providers;

/// <summary>
/// One named value in a provider's contract, of one shape.
/// </summary>
/// <param name="Name">
/// The output's name; widgets bind to it as <c>provider.output</c>.
/// </param>
/// <param name="Shape">
/// The form its value takes.
/// </param>
/// <param name="Unit">
/// A Metric's unit, such as <c>%</c> or <c>MiB</c>.
/// </param>
/// <param name="Max">
/// A Metric's fixed maximum, when it has one.
/// </param>
/// <param name="Columns">
/// A Table's columns.
/// </param>
public sealed record Output(String Name, Shape Shape, String Unit, Double? Max, String[] Columns);
