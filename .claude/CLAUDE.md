## Maintainer or contributor

Decide this first, from `git remote get-url origin`, and say which it is:

- **Maintainer**: `origin` is the `Tharga/Team` repository on GitHub. Everything below applies, the environment
  preflight in step 2 included.
- **Contributor**: `origin` is anything else, such as a fork. `$DOC_ROOT` and every reference under it are the
  maintainer's private notes, so they are not there. Do not stop for them and do not look for them. Work from
  `CONTRIBUTING.md` (imported below) and `.claude/mission.md`, skipping its External References. Say in the pull request
  description that the maintainer's private references were not read. Steps 1 and 3 below still apply.

The rules a change is reviewed against, for both: @../CONTRIBUTING.md

`CONTRIBUTING.md` is the part of the shared instructions that a change to this repository needs, so the two agree. If
they differ, the shared instructions win in a maintainer's session: bring `CONTRIBUTING.md` up to date in the same
change.

## Session Continuity

### Starting a session
1. Run `git status` to check for uncommitted changes
   - If uncommitted changes exist, alert me immediately and stop
   - Do not proceed until I have confirmed how to handle them (commit, stash, or discard)
2. **Maintainer:** read `.claude/mission.md` in full. It lists external references under two categories:
   - **`shared-instructions.md` is binding rules, not data.** Read it in full and treat every rule inside as if it were written directly in this CLAUDE.md. Whenever the user asks a question (requests/TODOs/features/etc.), re-check the relevant section of shared-instructions.md before answering — do not answer from the primary data source alone. If `mission.md` has an override, the override wins.
   - **Data references** (backlog, incoming requests, plans, etc.) are sources to survey — read them for content.
   - **Environment preflight — do this before reading any reference and before any work.** Several External References live under `$DOC_ROOT` (the SynologyDrive Notes folder), so the session cannot run without it. Resolve `$DOC_ROOT` from the environment variable defined in `~/.claude/settings.json`.
     - If `$DOC_ROOT` is **unset/empty**, does not point to an existing directory, or **any** `$DOC_ROOT/...` reference cannot be read: **STOP — do not continue the session.** Ask me to prepare the environment by adding the following to `~/.claude/settings.json` and then **restarting the session** (the env var is only loaded at startup):
       ```json
       { "env": { "DOC_ROOT": "<absolute path to the SynologyDrive Notes folder on this machine>" } }
       ```
     - Do not guess paths, skip a reference, or proceed on partial information — every External Reference must be readable before work begins.
3. Check if `plan/` exists in the project root.
   - If `plan/plan.md` exists, summarize what has been done and what the next step is.
   - If `plan/feature.md` exists, read the current feature scope.
   - If neither exists, ask me how I would like to proceed.

### During a session
After completing each step in the plan:
- Mark it as `[x]` done in `plan/plan.md`
- Add a brief note about what was done and any important decisions made
- Mark the next step as `[~]` in progress

### Ending a session
- Update `plan/plan.md` with the current status of all steps
- Add a "Last session" note summarizing what was completed and what comes next
- Note any README.md changes that will be needed when the feature is complete

