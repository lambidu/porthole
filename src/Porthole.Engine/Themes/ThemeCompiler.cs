using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Blazorify.Bootstrap;
using Blazorify.Sass;
using Microsoft.Extensions.Logging.Abstractions;

namespace Porthole.Engine.Themes;

/// <summary>
/// Compiles the themes in the data folder's <c>themes/</c> to CSS, each once.
/// </summary>
public sealed partial class ThemeCompiler {
	// Blazorify reads its embedded Bootstrap into a process-wide cache that two threads cannot fill at once.
	private static readonly Lock extracting = new Lock();

	private readonly String folder;
	private readonly ConcurrentDictionary<String, Lazy<Theme>> compiled = [];

	/// <summary>
	/// Creates a compiler over a data folder.
	/// </summary>
	/// <param name="folder">
	/// The data folder, holding <c>themes/</c>.
	/// </param>
	public ThemeCompiler(String folder) {
		ArgumentNullException.ThrowIfNull(folder);

		this.folder = Path.Combine(folder, "themes");
	}

	/// <summary>
	/// The compiled theme of the given name, compiled on first use.
	/// </summary>
	/// <param name="name">
	/// The theme's name, its file's name without <c>.scss</c>.
	/// </param>
	/// <returns>
	/// The theme, or null when there is no such file.
	/// </returns>
	public Theme? Find(String name) {
		ArgumentNullException.ThrowIfNull(name);

		var file = Path.Combine(this.folder, $"{name}.scss");
		if (Path.GetFileName(name) != name || name.Contains("..", StringComparison.Ordinal) || !File.Exists(file)) {
			return null;
		}
		return this.compiled.GetOrAdd(name, (key) => {
			return new Lazy<Theme>(() => {
				// A theme is Bootstrap's variables followed by rules of its own. The variables must come before
				// Bootstrap to change it, and the rules after it to win, so the file is split around the import.
				var variables = new StringBuilder();
				var rules = new StringBuilder();
				var inVariable = false;
				foreach (var line in File.ReadAllLines(file)) {
					inVariable = inVariable || ThemeCompiler.VariableStart().IsMatch(line);
					(inVariable ? variables : rules).AppendLine(line);
					inVariable = inVariable && !line.TrimEnd().EndsWith(';');
				}
				var bootstrap = default(String);
				lock (ThemeCompiler.extracting) {
					bootstrap = new ResourceFileManager(NullLogger<ResourceFileManager>.Instance).EnsureThemeOnDisk(new BootstrapOptions().Themes["bootstrap"]);
				}
				var css = new SassCompiler(NullLogger<SassCompiler>.Instance).Compile(
					$"{variables}\n@import \"bootstrap/bootstrap\";\n{rules}",
					new SassCompilerOptions { IncludePaths = [bootstrap] }
				);
				return new Theme(css, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(css)))[..8]);
			});
		}).Value;
	}

	[GeneratedRegex(@"^\$[\w-]+\s*:")]
	private static partial Regex VariableStart();
}
