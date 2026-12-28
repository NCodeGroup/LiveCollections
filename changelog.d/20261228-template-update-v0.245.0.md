### Changed

- Updated from project-template v0.238.0 to v0.245.0: the agent commands, prompts, skills and agents, the template's scripts and instructions, and its decision records, with new ones through project-template ADR-0957. The workflow commands wait on pull requests and on a merge commit's runs with `.template/watch-pull-requests.mjs`, which takes no model turns while it waits, and Claude Code's longer commands are split into parts under `.claude/command-parts/`.
- `.github/copilot/settings.json` starts Copilot CLI on the Sonnet model and adds no `Co-authored-by: Copilot` trailer, and `.claude/settings.json` raises the subagent depth the coordinators need.
- `build/dod.ps1 -Serial` runs the solution's test projects one after another, and `.template/Test-Coverage.ps1` leaves out the source files of a package built on Windows when it collects coverage on Linux and macOS.
