namespace Porthole.Engine.Expressions;

/// <summary>
/// The previous value and time seen by each <c>rate</c> call, kept between evaluations by whoever evaluates the
/// expression repeatedly.
/// </summary>
public sealed class Samples {
	private readonly Dictionary<Object, (Double Value, DateTimeOffset At)> previous = [];

	internal (Double Value, DateTimeOffset At)? Swap(Object site, Double value, DateTimeOffset at) {
		(Double Value, DateTimeOffset At)? last = this.previous.TryGetValue(site, out var found) ? found : null;
		this.previous[site] = (value, at);
		return last;
	}
}
