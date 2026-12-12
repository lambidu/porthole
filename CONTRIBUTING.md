# Contributing to Porthole

Thanks for helping. Porthole is small and opinionated, so a few rules keep it readable.

## Before you start

- **Read `SPEC.md` and `ROADMAP.md`.** `SPEC.md` is the design; `ROADMAP.md` says what is built
  and what comes next.
- **A definition file may be enough.** Many additions are a provider, widget, layout or theme
  in the data folder, with no code change at all.
- **Open an issue first for anything large,** so we can agree on the design before you build it.
  If the design changes, `SPEC.md` changes in the same pull request.

## Branches and pull requests

- Branch from `dev` and open the pull request against `dev`. `main` only takes releases from
  `dev`, squashed.
- Both branches are protected: changes arrive by pull request, CI must pass, and the code owner
  reviews.
- Keep a pull request to one change. Fill in the checklist in the template.

## Releases

- Every merge into `dev` publishes a preview, such as `v0.2.0-preview.202612121835`, on the
  [releases page](https://github.com/lambidu/porthole/releases).
- Every merge into `main` publishes the release named by `VersionPrefix` in
  `Directory.Build.props`, following [semantic versioning](https://semver.org/). The pull request
  from `dev` to `main` raises it: the patch number for fixes, the minor number for new features,
  the major number for changes that break existing definitions. CI refuses a pull request into
  `main` whose version is already released.

## Commits

Write `type (scope): what is now true`, for example
`fix (providers): a fetch that began before an action no longer overwrites the one the action asked for`.
Types are `feat`, `fix`, `docs`, `test`, `refactor` and `chore`. Commit in your own name.

## Tests

- Every new behaviour and every fix ships with its test in the same commit.
- **Watch each test fail before you make it pass.** A test that could not fail tests nothing.
  A bug is reproduced as a failing test before it is fixed.
- UI changes are also checked in a real browser, at the device's screen size.

```sh
dotnet build src/Porthole.slnx
dotnet test src/Porthole.slnx
```

## Code

- Use `SPEC.md`'s vocabulary for classes, files, definition elements and UI text. A new concept
  gets its term in the glossary first.
- Follow `.editorconfig` and the code around your change. The short version is in
  [AGENTS.md](AGENTS.md).
- Comments explain why, for someone reading cold. No references to issues, plans or tasks.

## Using an AI assistant

You are welcome to. Point it at [AGENTS.md](AGENTS.md), review everything it writes, and do not
add AI co-author lines to commits or pull requests. You are the author of what you submit.

## Conduct and security

Everyone here follows the [code of conduct](CODE_OF_CONDUCT.md). Report security problems
privately, as [SECURITY.md](SECURITY.md) describes.
