namespace Porthole;

/// <summary>
/// Refuses any request that names another host or comes from another site. Without authentication, this is what
/// keeps a web page open in a browser on the PC from reaching the UIs, by DNS rebinding or a cross-site WebSocket.
/// </summary>
public sealed class OwnOriginOnly {
	private static readonly String[] OwnNames = ["localhost", "127.0.0.1"];

	private readonly RequestDelegate next;

	/// <summary>
	/// Creates the middleware.
	/// </summary>
	/// <param name="next">
	/// The rest of the pipeline.
	/// </param>
	public OwnOriginOnly(RequestDelegate next) {
		this.next = next;
	}

	/// <summary>
	/// Passes the request on only if its <c>Host</c>, and its <c>Origin</c> when it has one, name this server.
	/// </summary>
	/// <param name="context">
	/// The request.
	/// </param>
	/// <returns>
	/// A task that completes when the request has been handled.
	/// </returns>
	public async Task InvokeAsync(HttpContext context) {
		var port = context.Connection.LocalPort;
		var host = context.Request.Host;
		if (!OwnOriginOnly.OwnNames.Contains(host.Host, StringComparer.OrdinalIgnoreCase) || (host.Port ?? 80) != port) {
			context.Response.StatusCode = StatusCodes.Status400BadRequest;
			return;
		}

		var origin = context.Request.Headers.Origin.ToString();
		if (origin.Length > 0) {
			var own = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
				&& uri.Scheme == Uri.UriSchemeHttp
				&& OwnOriginOnly.OwnNames.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
				&& uri.Port == port;
			if (!own) {
				context.Response.StatusCode = StatusCodes.Status403Forbidden;
				return;
			}
		}

		await this.next(context).ConfigureAwait(false);
	}
}
