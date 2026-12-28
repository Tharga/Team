# Plan
- [x] Branch from master
- [x] Failing tests for the parts and the tool catalog
- [x] `ApiCopyBlock`, `ApiRestView`, `ApiMcpView`, `IApiToolCatalog`
- [x] Full tests, clean build, local commit
- [ ] After Tharga.Blazor 3.1 and Tharga/Team#686: `ApiView`, the sample, the guidelines and the implementation guide
- [ ] Browser check, full tests, clean build, docs build, commit
- [ ] Review, then close: archive the plan, push, pull request

## Decisions
- The catalog is in Tharga.Team.Service: Tharga.Team.Mcp does not reference the Blazor package, and should not.
- Names that the host does not set come from the application's title.
- The copy block is `ApiCopyBlock`: `CopyBlock` is the name in the sample, which hosts have been told to copy, and two components of one name do not compile.

## Last session
The separate parts are done and tested, not yet seen in a browser. `ApiView` waits for Tharga.Blazor 3.1 (Tharga/Blazor#50) and then Tharga/Team#686.
