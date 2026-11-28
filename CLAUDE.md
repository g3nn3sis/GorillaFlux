# CLAUDE.md

@AGENTS.md

## Claude Code specifics

- `AGENTS.md` above is the source of truth for architecture, boundaries, and the add/modify/delete procedures.
  If a request conflicts with its hard boundaries, stop and tell the user instead of working around them.
- Shell is Windows. The installed-API check needs Windows PowerShell (`powershell`); `pwsh` is not installed.
- Always build with `-p:CI=TRUE`. A plain Release build writes into the user's game folder, which is an
  install the user has not approved.
- Follow **Code standards** in `AGENTS.md` strictly: never add comments to code, including XML docs. Make the
  code self-explanatory with names, extracted methods and named constants; record any reason that code cannot
  express in the AGENTS.md Design notes.
- Commit on `master` without asking once a change builds and passes the checks (see **Git** in `AGENTS.md`).
  Never branch for a change, and never push unless asked.
- Put decompiled game code and other scratch output in the session scratchpad, never in the repository.
- Before calling a feature change done: build, run both check suites, update README/MODLOG, and state what
  was not verified in the real game (usually: runtime behaviour and headset performance).
