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
	// Bootstrap's SCSS is written to a shared temporary folder once per process. Writing it again for every theme would
	// truncate files another compile is reading, and Blazorify's resource cache cannot be filled by two threads at once.
	private static readonly Lazy<String> Bootstrap = new Lazy<String>(() => {
		return new ResourceFileManager(NullLogger<ResourceFileManager>.Instance).EnsureThemeOnDisk(new BootstrapOptions().Themes["bootstrap"]);
	});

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
		var theme = this.compiled.GetOrAdd(name, (key) => {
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
				var css = new SassCompiler(NullLogger<SassCompiler>.Instance).Compile(
					$"{variables}\n@import \"bootstrap/bootstrap\";\n{rules}",
					new SassCompilerOptions { IncludePaths = [ThemeCompiler.Bootstrap.Value] }
				);
				return new Theme(css, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(css)))[..8]);
			});
		});
		try {
			return theme.Value;
		} catch {
			// A failure is not kept, so a fixed file or a passing fault compiles on the next request.
			this.compiled.TryRemove(new KeyValuePair<String, Lazy<Theme>>(name, theme));
			throw;
		}
	}

	[GeneratedRegex(@"^\$[\w-]+\s*:")]
	private static partial Regex VariableStart();
}
