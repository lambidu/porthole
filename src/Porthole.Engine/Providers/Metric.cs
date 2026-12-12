namespace Porthole.Engine.Providers;

/// <summary>
/// A Metric output's value at one moment.
/// </summary>
/// <param name="Value">
/// The value.
/// </param>
/// <param name="Unit">
/// Its unit, such as <c>%</c>.
/// </param>
/// <param name="Max">
/// Its maximum, when it has one.
/// </param>
/// <param name="At">
/// When it was taken, by the PC's clock.
/// </param>
public sealed record Metric(Double Value, String Unit, Double? Max, DateTimeOffset At);
