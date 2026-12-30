### Changed

- Updated from project-template v0.245.0 to v0.252.0: the agent commands, prompts, skills and agents, the template's scripts and instructions, and its decision records, with new ones through project-template ADR-0972. `tag-release.yml` queues every waiting run instead of dropping all but the last, the landing check refuses a release version that another landing pull request names, and a planning command stops when an open pull request already makes a step's change.
- `.github/copilot/settings.json` starts Copilot CLI on the long context window.

### Fixed

- Copilot CLI and Claude Code each load every instruction file once. `AGENTS.md` names the files in `.github/instructions/` without importing them, `.claude/rules/agents.md` imports what Claude Code needs, and `.claude/rules/livecollections-csharp.md` points Claude Code at this project's C# conventions when it edits a `.cs` file.
