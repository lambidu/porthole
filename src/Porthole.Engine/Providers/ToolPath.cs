namespace Porthole.Engine.Providers;

/// <summary>
/// The folders the server looks in for the tools providers require and the programs they run. A service does not
/// inherit a desktop session's <c>PATH</c>, so the settings can add folders to it.
/// </summary>
public sealed class ToolPath {
	private readonly String[] folders;

	/// <summary>
	/// Creates a tool path.
	/// </summary>
	/// <param name="folders">
	/// The folders to look in, in order.
	/// </param>
	public ToolPath(IEnumerable<String> folders) {
		ArgumentNullException.ThrowIfNull(folders);

		this.folders = [.. folders];
	}

	/// <summary>
	/// The process's own <c>PATH</c> followed by the given folders.
	/// </summary>
	/// <param name="extra">
	/// Folders from the settings.
	/// </param>
	/// <returns>
	/// The tool path.
	/// </returns>
	public static ToolPath FromEnvironment(IEnumerable<String> extra) {
		var path = Environment.GetEnvironmentVariable("PATH") ?? String.Empty;
		return new ToolPath(path.Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Concat(extra));
	}

	/// <summary>
	/// Finds a tool.
	/// </summary>
	/// <param name="name">
	/// The tool's name, such as <c>nvidia-smi</c>, or an absolute path.
	/// </param>
	/// <returns>
	/// The tool's full path, or null when it is not found.
	/// </returns>
	public String? Find(String name) {
		if (System.IO.Path.IsPathRooted(name)) {
			return File.Exists(name) ? name : null;
		}
		var suffixes = OperatingSystem.IsWindows() ? new[] { ".exe", ".cmd", ".bat", String.Empty } : new[] { String.Empty };
		foreach (var folder in this.folders) {
			foreach (var suffix in suffixes) {
				var candidate = System.IO.Path.Combine(folder, name + suffix);
				if (File.Exists(candidate)) {
					return candidate;
				}
			}
		}
		return null;
	}
}
