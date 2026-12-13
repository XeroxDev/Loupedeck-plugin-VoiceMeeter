# Contributing

Thanks for your interest. Bug reports, device test results and pull requests are all welcome.

This repository is a fork of [XeroxDev/Loupedeck-plugin-VoiceMeeter](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter). Pull requests for this fork go to [furtiveloki/Loupedeck-plugin-VoiceMeeter](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter).

## Setting up

You'll need:

- Windows (VoiceMeeter and its Remote API are Windows-only)
- [Logi Options+](https://www.logitech.com/software/logi-options-plus.html), which installs Logi Plugin Service and the `PluginApi.dll` and `SkiaSharp.dll` the build references
- The .NET 10 SDK (pinned in `global.json`)
- [VoiceMeeter](https://voicemeeter.com) (Standard, Banana or Potato), to try your changes
- [gitleaks](https://github.com/gitleaks/gitleaks), for the pre-commit hook (`winget install Gitleaks.Gitleaks`)

Then, once per clone:

```bash
git config core.hooksPath .githooks              # commit message and secret checks
dotnet tool restore                              # LogiPluginTool, pinned in dotnet-tools.json
dotnet build src/VoiceMeeterPlugin.sln           # also points Logi Plugin Service at your build
dotnet test --project tests/VoiceMeeterPlugin.Tests
```

Restart Logi Plugin Service (from Logi Options+) to load your build. `dotnet clean src/VoiceMeeterPlugin.sln` removes the development link, so the installed plugin is used again. [DEVELOPER.md](DEVELOPER.md) covers the architecture, adding actions, debugging and packaging.

## Before you write code

Read [AGENTS.md](AGENTS.md). It's written for AI assistants but applies to everyone. In short:

- **Tests first** for any logic: write the failing test, make it pass, then tidy. The test project compiles the plugin's SDK-free files directly, so put new logic in such a file and keep it out of actions and drawing code (see "Automated tests" in [DEVELOPER.md](DEVELOPER.md#automated-tests)).
- **Zero warnings:** both projects treat warnings as errors.
- **Check VoiceMeeter parameters** against [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md) rather than from memory.
- **Don't rename** action classes, their namespace, parameter keys or action-editor fields: buttons users have already placed are stored by those names.
- **Connection changes:** if you touch connecting, polling, reconnecting or the offline placeholder, run the "Connection scenarios to check" in [DEVELOPER.md](DEVELOPER.md#connection-scenarios-to-check) with VoiceMeeter, and say in the PR which ones you ran.
- **Ask first** (open an issue) before adding a dependency or anything that stores data or talks to the network.

## Commits and pull requests

- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/): `type(scope): description`, with a body that says **why**; types `feat`, `fix`, `perf`, `refactor`, `test`, `docs`, `chore`, `build`, `ci` and `revert`, and `!` for a breaking change. The `commit-msg` hook checks the subject line.
- [release-please](https://github.com/googleapis/release-please) writes [CHANGELOG.md](CHANGELOG.md) and the release notes from the `feat`, `fix` and `perf` subjects, so write those for users. Don't edit the changelog or the version numbers yourself.
- Keep each commit to one logical change, with the build and tests passing.
- Update the docs in the same commit when behaviour, structure or commands change: [README.md](README.md) for what users see, [DEVELOPER.md](DEVELOPER.md) and [API.md](API.md) for how it works.
- Markdown must pass `rumdl check .` (CI runs it).

Every pull request runs **Build and test**: a Release build with warnings as errors, the tests, a NuGet vulnerability check, and a packed, verified `.lplug4` you can download from the run's artifacts and install to try the change on a device. **Secret scan** runs gitleaks over the whole history, and **CodeQL** scans the code and workflows.

Pull requests are squash-merged, so your commits don't need to be signed. The one exception is the maintainer's upstream sync PRs, which are merged with a merge commit (see "Branch strategy" in [AGENTS.md](AGENTS.md)).

## AI assistants

- `AGENTS.md` holds the instructions for AI coding assistants, and `CLAUDE.md` points Claude Code at it. Most other assistants read `AGENTS.md` directly.
- Claude Code offers to install this project's plugins (listed in `.claude/settings.json`) when you trust the folder. Accept to get the project's SDK knowledge and agents.
- Run `git config core.hooksPath .githooks` once after cloning. The hooks check commit messages and scan staged changes for secrets ([gitleaks](https://github.com/gitleaks/gitleaks) must be installed).
- Don't skip the hooks (`--no-verify`). CI repeats the secret scan, but not the commit message check.

## Licence

By contributing you agree that your contribution is released under the [MIT License](LICENSE).
