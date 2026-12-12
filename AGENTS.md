# Instructions for AI assistants

Read this before changing anything in this repository. People using any assistant (Claude,
Copilot, Cursor, Codex and others) should point it here.

## Read first

- `SPEC.md` is the design. A settled decision is written into it; an open one is listed under
  "Open decisions". Code that disagrees with the spec is a question for the maintainer, not a
  quiet change to either.
- `SPEC.md`'s glossary is the only vocabulary. Classes, files, definition elements and UI text
  use its terms. A new concept gets its term in the glossary first.
- `ROADMAP.md` is Goal › Task › Step at indents 2, 4 and 6. Lines are named for what is true
  once done. Only work merged to `dev` is ticked, and the counters on the project line are
  recomputed in the same edit.

## Scope

- Do exactly what was asked. No extra abstractions, options or refactors of nearby code.
  Mention what looks missing instead of building it.
- The repository describes the product, never the person running it: no device models,
  personal projects, hostnames, paths or "my PC" in code, tests, docs or commit messages. Test
  fixtures use made-up names.

## Tests

- Every new behaviour and every fix ships with its test, in the same commit.
- Prove each test red before making it green: a missing capability fails to compile first,
  then fails on behaviour; a bug is reproduced as a failing test before the fix. A test that
  cannot be made to fail is deleted.
- UI work is checked in a real browser before it is called done.

## Code style (C#, Razor, JavaScript)

- Tabs in `.cs`, `.razor`, `.js`, `.json`; two spaces in `.csproj`, `.props`, `.yml`, `.slnx`.
  LF line endings. `.editorconfig` has the rest.
- Always `this.` for members. BCL type names (`String`, `Int32`, `Boolean`), never the
  keywords. `var` for locals.
- No expression-bodied members, lambdas included: full `{ }` blocks. Braces always, open brace
  on the same line, `} else {`.
- `is null` / `is not null`. Throw as a statement, never `?? throw`.
- Private fields are camelCase without an underscore. Identifiers we declare end in `ID`, not
  `Id`. No `Async` suffix on our own methods.
- No method with a single caller: keep the logic where it is used.
- Every public member has XML docs, with tags on their own lines. Comments explain why, never
  restate the code, and never cite plans, tasks or issues.
- Constructor injection, Blazor code-behind included. A component is `Name.razor` plus
  `Name.razor.cs`, never an inline `@code` block. A routable component's name ends in `Page`.
- JavaScript is ES modules, with semicolons and single quotes, and the DOM API directly.

## Branches and commits

- Branch from `dev`; pull requests go to `dev`. `main` takes releases, squashed.
- Commits read `type (scope): what is now true`. Commit in the human author's name, with no
  AI co-author or "generated with" lines.
- Local-only material goes in dot-named folders, which are gitignored. `.github/` is the one
  tracked exception.
