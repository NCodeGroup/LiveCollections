### Changed

- Updated from project-template v0.234.0 to v0.238.0: the agent commands, prompts, skills and agents, the template's scripts and instructions, and its decision records ADR-0159, ADR-0160 and ADR-0927 to ADR-0946. The rule against nested calls no longer counts creating an array as a call, and the rule against flag parameters binds only public and protected members.
- A plan can hold its pull request for a check a person makes, on a `- Hold:` line under its Decisions, which `AGENTS.md`'s Landing section describes. No run lands a pull request that holds for a person.
- The new `code-review-pin.yml` workflow adds a `Code review pin` job that loads the NCode Review release a pull request pins, and the merge gate requires it. Once this update has merged, run `tools/Set-RepositoryBaseline.ps1 -Repo NCodeGroup/LiveCollections` from a clone of the template, so the gate counts the job.
- `code-review.yml` lists the review steps' inputs in the template's order, with the same values, and `publish.yml`'s comment describes the prerelease tags a person publishes by hand.
