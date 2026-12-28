# Plan
- [x] Branch from master
- [x] Failing tests for the parts and the tool catalog
- [x] `ApiCopyBlock`, `ApiRestView`, `ApiMcpView`, `IApiToolCatalog`
- [x] Full tests, clean build, local commit
- [x] After Tharga.Blazor 3.1 and Tharga/Team#686: `ApiView`, the sample, the guidelines and the implementation guide
- [x] Browser check, full tests, clean build, docs build, commit
- [ ] Review, then close: archive the plan, push, pull request

## Decisions
- The catalog is in Tharga.Team.Service: Tharga.Team.Mcp does not reference the Blazor package, and should not.
- Names that the host does not set come from the application's title.
- The copy block is `ApiCopyBlock`: `CopyBlock` is the name in the sample, which hosts have been told to copy, and two components of one name do not compile.
- `Keys`, `Rest` and `Mcp` of `ApiView` replace what a tab holds. One way covers both the host's own content and the parts' settings, and the settings stay typed.
- The tools are looked up for the selected team, not for the team in the user's claims: the instructions are for a key of that team. Found in the browser, where a user without access to the team saw no tools.

## Last session
All built, tested and seen in a browser. Next: review, then close.
