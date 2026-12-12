using Porthole.Engine.Themes;

namespace Porthole.Tests.Unit.Themes;

/// <summary>
/// Compiling a theme, Bootstrap's variables and the theme's own rules, to the CSS the device receives.
/// </summary>
public sealed class ThemeCompilerTests : IDisposable {
	private readonly String folder = Directory.CreateTempSubdirectory("porthole-").FullName;

	/// <summary>
	/// The theme's variables reach Bootstrap, and its own rules come after Bootstrap's so they win.
	/// </summary>
	[Fact]
	public void Find_Theme_SetsVariablesAndOverridesBootstrap() {
		this.WriteTheme("dark", """
			$body-bg: #101418;
			$theme-colors: (
				"primary": #5e81ac,
			);
			.card { border: none; }
			""");

		var theme = new ThemeCompiler(this.folder).Find("dark");

		Assert.NotNull(theme);
		Assert.Contains("--bs-body-bg: #101418", theme.Css);
		Assert.Contains("--bs-primary: #5e81ac", theme.Css);
		Assert.EndsWith(".card {\n  border: none;\n}", theme.Css.TrimEnd());
		Assert.Matches("^[0-9a-f]{8}$", theme.Version);
	}

	/// <summary>
	/// Themes asked for at the same moment, as the Display and the Admin do when the server starts, all compile.
	/// </summary>
	[Fact]
	public void Find_ThemesAtOnce_AllCompile() {
		var names = Enumerable.Range(0, 8).Select((index) => {
			return $"theme{index}";
		}).ToList();
		foreach (var name in names) {
			this.WriteTheme(name, "$body-bg: #101418;");
		}
		var compiler = new ThemeCompiler(this.folder);

		Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = names.Count }, (name) => {
			Assert.NotNull(compiler.Find(name));
		});
	}

	/// <summary>
	/// A theme that failed to compile is compiled again the next time it is asked for, so a fixed file, or a passing
	/// fault, does not leave the Display without its theme until a restart.
	/// </summary>
	[Fact]
	public void Find_AfterAFailure_CompilesAgain() {
		this.WriteTheme("dark", "$body-bg #101418;\n.card { border: none; }");
		var compiler = new ThemeCompiler(this.folder);
		Assert.ThrowsAny<Exception>(() => {
			return compiler.Find("dark");
		});
		this.WriteTheme("dark", "$body-bg: #101418;\n.card { border: none; }");

		var theme = compiler.Find("dark");

		Assert.NotNull(theme);
		Assert.Contains("--bs-body-bg: #101418", theme.Css);
	}

	/// <summary>
	/// A theme that does not exist, or a name that reaches outside the themes folder, finds nothing.
	/// </summary>
	[Theory]
	[InlineData("missing")]
	[InlineData("../dark")]
	public void Find_NoSuchTheme_IsNull(String name) {
		Directory.CreateDirectory(Path.Combine(this.folder, "themes"));
		File.WriteAllText(Path.Combine(this.folder, "dark.scss"), "$body-bg: #101418;");

		Assert.Null(new ThemeCompiler(this.folder).Find(name));
	}

	/// <inheritdoc />
	public void Dispose() {
		Directory.Delete(this.folder, true);
	}

	private void WriteTheme(String name, String scss) {
		Directory.CreateDirectory(Path.Combine(this.folder, "themes"));
		File.WriteAllText(Path.Combine(this.folder, "themes", $"{name}.scss"), scss);
	}
}
