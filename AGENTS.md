# AGENTS.md

Entry point for every AI agent working in this repository (Claude Code, Codex, Cursor, ...).
`CLAUDE.md` only points here.

## Project

Pho is a mock web service: a configurable stub server used to imitate real web services during
testing (comparable to WireMock, Mockoon, or MockServer). Test authors define fake endpoints and
canned responses through a web UI; Pho serves them so a system under test can run against a
controllable stand-in. It also records received requests so calls can be verified.

## Spec-first, in three layers

The specification leads and code follows. Update the specification in the same change as the
behavior. It is split into three layers; put each fact in the right one.

| Layer | Holds | Must not hold |
|---|---|---|
| [`SPEC.md`](SPEC.md) | What the product does, in product language, stack-free. Requirement IDs (F1.x, R-x, M-x, ...) are stable and cited from code comments. | Hosting, ports, endpoints, frameworks, storage technology, code or JSON samples, Gherkin, process rules. |
| Gherkin feature files in [`tests/Pho.Test.Acceptance/Features/`](tests/Pho.Test.Acceptance/Features) | Decisions and behavior verified at a more granular level, still without saying *how* (e.g. "the service reports when it is healthy", "the default ports are ..."). Executable. | Mechanism (URLs, class names, markup). |
| Code, including the step definitions behind the Gherkin | The exact mechanism (e.g. the `/health` endpoint the compose healthcheck uses). | - |

- Things that merely exist to support a decision (health endpoint, default ports, file names,
  schemas) live in Gherkin and/or code and in this file, never in `SPEC.md`.
- Every behavior in a scenario must trace to a `SPEC.md` requirement or to a decision recorded in
  this file.
- Coding standards and process rules live here, not in `SPEC.md`.
- **Regenerating this implementation takes `SPEC.md` + the feature files + this file together.**
  Keep all three complete enough for that.
- Undecided items are marked inline in `SPEC.md` with `> **Open question:**` callouts.

## Stack

.NET 10 (`net10.0`) · ASP.NET Core (hosts the mock-serving surface and in-process authoring
services) · Blazor Web App, Interactive Server render mode · EF Core + SQLite · Dockerfile + Docker
Compose · agent interface: official C# MCP SDK `ModelContextProtocol.AspNetCore` 2.4.x (Streamable
HTTP) · Markdig 1.6.0 (renders the built-in help) · tests: xUnit + FluentAssertions **7.x (never 8.0.0+)**, Reqnroll (xUnit) for Gherkin,
bUnit for UI scenarios, the `ModelContextProtocol` client for agent scenarios, `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory<Program>`) for
hosted-app tests. A future authentication candidate is Active Directory in front of the admin UI
(not v1).

## Build / Test / Run

Solution file is `Pho.slnx` (the .NET 10 XML solution format); arg-less commands find it.

- Build: `dotnet build`
- Test all: `dotnet test`
- Single test: `dotnet test --filter "FullyQualifiedName~<substring>"`
- Run the app: `dotnet run --project src/Pho.Web`

## Structure

```
Pho.slnx
src/
  Pho.Domain/          entities + pure logic (matching, history, tree rules, drafts); no external deps
  Pho.Infrastructure/  EF Core DbContext (SQLite), repositories, porter, history store, retention pruning
  Pho.Web/             ASP.NET Core host: Blazor UI + mock-serving middleware + in-process app services
    Help/              built-in help: help.md (embedded resource, the one source) + HelpDocument
    Mcp/               agent interface: PhoTools (tools), PhoResources (resources), PhoViews (read
                       models), StubInput (tool input), McpJson + AddPhoMcp (registration)
tests/
  Pho.Test.Unit/         pure in-memory logic tests (refs Pho.Domain)
  Pho.Test.Integration/  real SQLite/EF Core and WebApplicationFactory-hosted app
  Pho.Test.Acceptance/   Features/*.feature + step definitions (Reqnroll + xUnit; HTTP via
                         WebApplicationFactory, UI via bUnit)
Dockerfile  docker-compose.yml  install.sh  SPEC.md  TODO.md  TODO/
```

### Concept to code names

stub = `Stub`; matching rules = `RequestMatcher` (method `HttpMethodMatch`, path
`PathMatcher`/`PathMatchType`, query/header `ParamMatcher`, value rule `MatchRule`/`MatchRuleType`,
`IgnoreCase`); response definition = `ResponseDefinition` (+ `HeaderValue`); group = `Group`
(`ParentGroupId`); received request = `ReceivedRequest` (`MatchOutcome` MatchedOne/NoMatch/Ambiguous,
`MatchedStubIds`, `ResponseStatus`); configuration = `ConfigSnapshot`; configuration revision =
`ConfigRevision` (stored as `ConfigRevisionRecord`: Sequence, CreatedAt, Summary, StateJson; current
position in the single-row `HistoryState`); resolution = `MockResolver`/`MockServer`; configuration change (one action = one revision, shared by
UI and agent interface) = `ConfigurationCommands` (refusal = `CommandRejectedException`); history
list = `ConfigHistory`/`ConfigRevisionInfo`; history retention = `ConfigHistoryRetention`, undo floor = `HistoryFloor`; agent interface = `Pho.Web.Mcp`; editor draft =
`StubDraft`; tree = `GroupTree`, `TreeFlattener`, `TreeRow`, `TreeSelection`, `TreeDeletion`,
`TreeMoveRules`, `TreeExpansion`, `TreeStubSelection`; group rename = `ConfigurationCommands.RenameGroupAsync` + inline form in `GroupTreeView` (`GroupRename` event); matched stubs of a received request = `MatchedStubNames.Resolve` -> `MatchedStub(Id, Name)` (looked up from current stubs at display time via `StubLabel.For`; a deleted stub shows as `deleted stub <id>`; nothing stored, no schema change; the UI summary shows `matched: <name>`, the detail lists them, MCP `get_received_request` adds `matchedStubs`); Basic helper = `BasicAuth`; body helpers =
`BodyFormatter`; import modes = `ImportMode.ReplaceAll/Merge`; built-in help = `HelpDocument`
(`Help/help.md`, page `Components/Pages/Help.razor`, endpoint `/llms.txt`); live status message =
`_status` in `Stubs.razor` (`role="status"`); move without dragging = `Stubs.MoveSelectionAsync`
(shares `MoveAsync` with the drop handler); accessibility checks = `Accessibility` (acceptance
`Support/`).

## Development process and coding standards

- **BDD/TDD, Red -> Green -> Refactor.** Acceptance criteria are Gherkin scenarios in
  `tests/Pho.Test.Acceptance/Features/`. Write the failing test from the criterion, then the
  minimum code to pass, then refactor. Given/When/Then appears only in feature files.
- **Test type drives the project, because it drives dependencies:**
  - pure, in-memory logic -> `Pho.Test.Unit` (xUnit, FluentAssertions, production projects only);
  - real infrastructure (SQLite/EF Core, the hosted app) -> `Pho.Test.Integration`
    (+ EF Core/SQLite, `Mvc.Testing`);
  - scenarios -> `Pho.Test.Acceptance` (+ Reqnroll, `Mvc.Testing`, bUnit). Steps drive the mock
    surface over HTTP and the UI through bUnit; no browser automation. Keep `.feature` text free
    of mechanism.
- Domain-first: start TDD in `Pho.Domain`. Add projects incrementally as their first tests are written.
- FluentAssertions stays on 7.x in every test project.
- Code comments cite `SPEC.md` by requirement ID or section; keep them correct when `SPEC.md` changes.
- If a scenario exposes a real gap between spec and code, report it rather than papering over it.
  Tag it `@gap` with the reason; it then shows as skipped in `dotnet test`. Set `PHO_RUN_GAPS=1`
  to run gap scenarios and watch them fail. Remove the tag when the gap is closed.
  Gaps should also become TODO items, with the requirement removed from the spec (and the scenario
  from the feature file) until implemented; the TODO detail file keeps the text to restore.
- **No hidden agent-directed text (SPEC.md F14.6).** Never put text aimed at AI agents (or
  anyone) where the person using the page cannot see it: no hidden/`aria-hidden`/off-screen
  elements with words, no instructions in HTML comments (Razor `@* *@` comments are fine: they are
  not rendered), no `<meta>` beyond charset and viewport. Agents treat hidden instructions as
  likely prompt injection; guidance for agents goes in the visible help (`Help/help.md`).
  `aria-hidden` is only for decorative symbols (e.g. the folder glyph). Enforced by the F14
  scenario "No served page carries text the person cannot see".
- **Accessible markup (SPEC.md F14).** Every input/select/textarea gets a wrapping `<label>` or an
  `aria-label`; every button a visible text or `aria-label` (icon-only and per-row buttons say
  what they act on, e.g. "Remove header rule Authorization"). New controls must pass
  `Accessibility.UnnamedControls`, which the F14 scenarios run over the stubs screen with the
  editor open, the received-requests view with details open, and every served page.
- Each acceptance scenario gets its own app instance and in-memory SQLite database; setup steps go
  through Pho's own services so history/undo behave as for a user. The "default addresses"
  scenario binds the real ports 8931/8932, so it fails if a local Pho is already running.

## Architecture and technical decisions

- **Two ports.** Admin UI on **8931** (Blazor UI incl. `/help`, `/export`, `/llms.txt`, `/health`, `/mcp`, static assets); mock-serving
  surface on **8932**. Configurable via `Pho:AdminPort` / `Pho:MockPort` (env `Pho__AdminPort` /
  `Pho__MockPort`). Kestrel `ListenAnyIP` on both (skipped in the `Testing` environment, where
  TestServer has no sockets).
- **Routing.** `Program.cs` uses `app.MapWhen(policy.IsMockTraffic, mockApp =>
  mockApp.UseMiddleware<MockServingMiddleware>())`. `IMockTrafficPolicy`/`PortMockTrafficPolicy`
  decide by `Connection.LocalPort == mockPort`; the abstraction lets tests force either side
  (`AlwaysMockTrafficPolicy` double). Every request on the mock port is mock traffic, so stub paths
  never collide with UI routes; the mock branch ends before any admin middleware, so PathBase never
  affects matching.
- **No REST authoring API.** Blazor components call in-process services directly. Every
  configuration change goes through `ConfigurationCommands` (`Pho.Domain`), which validates (via
  `StubDraft.Validate`, plus unknown-id checks), performs the change through `StubService` /
  `GroupService` / `TreeEditService` / `IConfigPorter`, and calls `ConfigHistoryService.RecordAsync`
  once with the summary, so one action is one revision and the UI and the agent interface record
  identical summaries. A refusal is a `CommandRejectedException` whose `Errors` are the editor's
  messages; nothing is changed or recorded. Only the mock-serving surface, the `/export` download,
  `/health`, `/llms.txt` and the agent interface `/mcp` are HTTP. Body format/validate, spell-check (browser
  `spellcheck="true"`) and theme are client-side concerns in the UI.
- **Agent interface (SPEC.md F13).** `ModelContextProtocol.AspNetCore`: `AddPhoMcp()` registers
  `AddMcpServer().WithHttpTransport().WithTools<PhoTools>(McpJson.Options).WithResources<PhoResources>()`;
  `app.MapMcp("/mcp")` is mapped after the PathBase middleware, so it lives on the admin port and
  under `Pho:PathBase` like `/health`, and never reaches `MockServingMiddleware`. No auth, always
  on. The SDK's default (2026-07-28 protocol) is **stateless** Streamable HTTP: no sessions, so no
  server-to-client resource-change notifications; each call resolves scoped services from its own
  request scope. JSON is camelCase with enum names (`McpJson.Options`, based on
  `McpJsonUtilities.DefaultOptions`).
  - Tools: `list_tree`, `get_stub`, `create_stub`, `update_stub` (whole-definition replace),
    `duplicate_stub`, `set_enabled`, `delete_items`, `move_items`, `add_group`, `rename_group`, `get_history`,
    `undo`, `redo`, `list_received_requests` (pageSize 1-200), `get_received_request`,
    `clear_received_requests`, `export_configuration`, `import_configuration` (`ReplaceAll`/`Merge`),
    `format_body` (`Json`/`Xml`), `basic_auth_rule`.
  - Stub shape: `StubInput` (in) / `StubView` (out, plus `id`) mirror the editor's fields (`method`,
    `pathType`, `path`, `queryParams`/`requestHeaders` rules `{name,type,value,ignoreCase}`,
    `bodyRule`, `status`, `responseHeaders`, `responseBody`), so `get_stub` output can be edited
    and sent back to `update_stub`. Input becomes a `StubDraft`, so validation is the editor's.
    `StubDraft.Status` is `int?` (null = cleared in the editor, refused as "Response status is
    required."); `StubInput.Status` stays a non-nullable `int` defaulting to 200, so an agent that
    omits `status` gets 200.
  - Errors: `CommandRejectedException` and unknown ids become `McpException`, which the SDK returns
    as a tool result with `isError: true` and the message.
  - Resources: `pho://tree`, `pho://history`, `pho://export`, templates `pho://stubs/{id}`,
    `pho://received-requests/{id}`; JSON text, same shapes as the tools.
  - An open Blazor circuit keeps its loaded state until its next `LoadAsync` (any action); it does
    not observe agent changes live (SPEC.md F13.10).
  - Tests: `McpEndpointTests` (Integration, `McpHost` = real app on in-memory SQLite + MCP client
    over `WebApplicationFactory`'s handler); scenarios in `F13-Agent-access.feature`
    (`AgentSteps`).
- **Stubs have no priority.** Multiple enabled stubs matching one request is an error (HTTP 500 +
  logged + flagged in the UI), not resolved by ranking.
- **History is whole-configuration** (`ConfigRevision`), not per-stub; this makes cascade-delete
  undo atomic. Logically a full snapshot per revision; any retained revision must restore exactly.
  Current implementation stores full JSON snapshots; sequence 0 is the implicit empty baseline
  (never stored); restore deletes and re-inserts all stubs and groups preserving ids.
- **History retention (SPEC.md H-8).** `ConfigHistoryService` takes `ConfigHistoryRetention`
  (from `Pho:ConfigHistoryRetentionDays`) and a `TimeProvider` (`TimeProvider.System`, registered
  with `TryAddSingleton`; tests substitute a shifted clock). Revisions are stamped with the clock's
  time (`AppendRevisionAsync(..., createdAt)`). The undo floor is `HistoryFloor.Of(revisions,
  current, cutoff)`: the newer of (a) the newest revision at or before the current one whose
  `CreatedAt` is older than `now - window` (its snapshot is the configuration when the window
  began, so the changes inside the window stay undoable) and (b) the oldest stored revision once
  revision 1 is gone; capped at the current sequence, 0 = empty baseline. It is derived from the
  stored revisions, so there is no extra column and existing databases work unchanged (EnsureCreated
  never alters an existing schema). `RecordAsync` prunes physically (`DeleteRevisionsBeforeAsync(floor)`)
  after appending, so the current revision and its redo revisions are never removed. `CanUndo` is
  `current > floor`; `ListAsync` (UI and `get_history`) lists revisions from the floor on.
  `ConfigHistoryRetention.Value` must be positive (a zero or negative setting fails start-up); a
  window longer than the representable past clamps the cutoff to `DateTimeOffset.MinValue`.
  `UndoAsync` returns false and changes nothing if the revision to restore is missing; only
  sequence 0 means the empty baseline.
- **Persistence.** EF Core + SQLite; schema created by `Database.EnsureCreated()` at start-up (not in
  `Testing`), no migrations. Stub `Request`/`Response` and received-request headers/matched ids are
  JSON columns via value converters. Matching runs in memory after loading all stubs per mock request
  (`EfStubStore.GetAll`).
- **Configuration keys.** `ConnectionStrings:Pho` (default `Data Source=pho.db`; container
  `Data Source=/data/pho.db`); `Pho:AdminPort`, `Pho:MockPort`; `Pho:ReceivedRequestRetentionHours`
  (default 24); `Pho:ConfigHistoryRetentionDays` (default 365, env `Pho__ConfigHistoryRetentionDays`);
  `Pho:PathBase`.
- **Export format.** JSON download from admin `/export` (`application/json`, attachment
  `pho-mocks.json`): the serialized `ConfigSnapshot` { Stubs, Groups }, enums as strings. Import reads
  JSON (max 10 MB via InputFile); `JsonException` -> "The file is not valid JSON."; null Stubs/Groups
  -> "The file is not a valid Pho export."; missing `IgnoreCase` deserializes to false (backward
  compatibility).

### Built-in help and `/llms.txt` (SPEC.md F15)

- One source: `src/Pho.Web/Help/help.md`, an `EmbeddedResource` with `LogicalName`
  `Pho.Web.Help.help.md`. `HelpDocument.Markdown(baseUrl)` returns it with the token
  `{{BASE_URL}}` replaced by the absolute, slash-terminated admin base URL (scheme + host +
  PathBase + `/`), so the text can state the agent interface both relative (`mcp`) and absolute.
  `HelpDocument.Html(baseUrl)` renders the same text with Markdig (`ToHtml`; pipeline with
  `DisableHtml()`, so raw HTML in the text is escaped, never passed through).
- `/help` (`Help.razor`) is a static SSR page (no render mode): `<article class="help">` with the
  rendered HTML, base URL from `NavigationManager.BaseUri` (which reflects PathBase and forwarded
  host/proto).
- `/llms.txt` is a `MapGet` next to `/export`, after the PathBase middleware (admin port only,
  honours `Pho:PathBase` and `X-Forwarded-Prefix`), `text/markdown; charset=utf-8`,
  `Cache-Control: no-store` (the text names the request's own address), base URL from
  `HelpDocument.BaseUrl(request)`.
- Links inside `help.md` are relative (`./`, `received`, `llms.txt`), so they resolve against
  `<base href>` on the page and against the `llms.txt` URL (the same directory) for agents.
- Scenarios: `F15-Built-in-help.feature` (`HelpSteps`): headings and links of the Markdown equal
  those of the page; the help's topics are its `##` headings, so renaming one means updating the
  scenario's topic table.

### Accessibility mechanism (SPEC.md F14)

- Layout: `<div class="page">` holding `<header>` (brand `<p class="brand">`, not a heading;
  `<nav aria-label="Main">` with Stubs, Received requests, Help; theme buttons in
  `role="group" aria-label="Theme"`) and `<main>`. Each page has its own `<h1>` (which
  `FocusOnNavigate` focuses) and `<PageTitle>` "<View> — Pho"; `App.razor` has no fixed `<title>`
  (HeadOutlet renders it). Stubs title: "Stubs — Pho", "New stub — Pho" or "Edit stub '<name>' —
  Pho" (name or default name). Not found: "Not found — Pho".
- Tree (`GroupTreeView`): the top-level drop area sits after (outside) the tree element, because
  a tree may only contain tree items. `role="tree"`, `aria-label="Stubs and groups"`,
  `aria-multiselectable`, `aria-activedescendant` = the active row's element id
  (`tree-row-<guid>`); rows are a flat list of `role="treeitem"` with `aria-level` (depth + 1),
  `aria-selected`, and `aria-expanded` only on groups with contents.
- Live regions: Stubs `<p class="status" role="status" aria-live="polite">` (always rendered),
  set through `Announce(message)`, which bumps `_statusSeq`; the text sits in a
  `<span @key="_statusSeq" data-announcement=...>` so the same words twice replace the node and
  are announced again. Opening a different stub clears `_status`. A failed import clears the
  status (its `role="alert"` error, also keyed by `_statusSeq`, is the only announcement);
  editor errors `<ul class="errors" role="alert">`; import error `role="alert"`; `BodyEditor`
  verdict inside an always-present `role="status"` span; received-requests: one always-present
  `<p role="status" aria-live="polite">` whose text (`Summary`) is the count/page or "No received
  requests."; details toggle `aria-expanded`.
- Status texts (exact, asserted by scenarios where quoted): "Saved '<name>'.", "Not saved: <n>
  problem(s) to fix.", "Duplicated as '<name>'.", "Deleted <plan>.", "Moved <n> row(s).",
  "Nothing was moved." / "Nothing was moved: a group cannot go inside itself or a group within
  it." (`TreeMoveRules.IntoOwnSubtree`), "Not moved: <errors>" (a `CommandRejectedException`
  from `MoveAsync`, e.g. the destination was deleted by an agent; the page then reloads), "Group
  not added: <errors>", "Enabled/Disabled <n> stub(s).", "Added group '<name>'.", "Undone.",
  "Redone.", "Imported the configuration.", "Import failed.", "Reverted to the saved version.".
- `data-testid` on key controls: `status`, `export`, `import-mode`, `import-file`, `new-stub`,
  `add-group`, `delete-selected`, `move-target`, `move-selected`, `undo`, `redo`, `save`,
  `revert`, `duplicate`, `close`, and on group rows `rename-group`, `rename-input`, `rename-save`,
  `rename-cancel`; the tree has `id="stub-tree"`.
- Stale state after reloads: `LoadAsync` resets `_moveTargetId` / `_newGroupParentId` to the top
  level when their group no longer exists. After a successful move (button or drop) the open
  draft's and baseline's `GroupId` are refreshed from the reloaded stubs, so a later save does not
  move the stub back. The edit title uses the baseline's (saved) name.
- Accessible names: rule rows `aria-label` "<Noun> name/rule/value", "Ignore case"; response
  header rows "Response header name/value"; body boxes `BodyEditor Label` ("Request body value",
  "Response body"); "New group name"; received filters "Method filter", "Path filter"; the
  import picker is wrapped in `<label>Import file</label>`.
- Checks (`Support/Accessibility.cs`): `UnnamedControls` (fields need a wrapping label with its
  own words, `label[for]`, `aria-label` or `aria-labelledby`; buttons/links need words or
  `aria-label`; also flags ids used more than once, since labels point at ids); `HiddenText`
  (elements with words that are `hidden`, `aria-hidden="true"`, styled invisible inline or
  `sr-only`/`visually-hidden`/`hidden`; HTML comments other than Blazor's markers; `<meta>` other
  than charset/viewport), run over every served page and over the interactive stubs screen with
  the editor and delete confirmation open. Limit: it does not evaluate the stylesheet, so a CSS
  rule hiding some other class would go unnoticed; never hide worded content with CSS. bUnit renders pages without the layout, so served pages
  are also checked over HTTP; page titles of interactive state are read by rendering `HeadOutlet`
  in the same bUnit context.

### Reverse proxy mechanics

- Every link the UI emits is relative to `<base href>` (navigation `./`, `received`, `help`; export
  `export`; Blazor script `_framework/blazor.web.js`). An absolute app link such as `/received`
  would resolve to the proxy root: that is a defect.
- `<base href>` = `Request.PathBase` + trailing `/`, or `/` when empty (`App.razor` `BaseHref`).
- PathBase sources (admin only): `UseForwardedHeaders` with `XForwardedProto | XForwardedHost |
  XForwardedPrefix`, `KnownNetworks`/`KnownProxies` cleared (headers only affect link generation); or
  `Pho:PathBase`, normalized (trimmed, slashes stripped, `/` prepended; accepts `Pho`, `/Pho`,
  `/Pho/`), applied via `UsePathBase` plus a fallback middleware that sets PathBase when absent.
- Compose/env: `PHO_PATH_BASE` -> `Pho__PathBase`. Blazor Server needs WebSocket upgrade through the
  proxy. IIS URL Rewrite/ARR sends no `X-Forwarded-Prefix`, so use `PHO_PATH_BASE`. Operator
  instructions live in `README.md`.

### Docker Compose hosting

- Single compose service `app` (SQLite in-process, no DB container): `build: .`, `image: pho`, ports
  `"${PHO_ADMIN_PORT:-8931}:8931"` and `"${PHO_MOCK_PORT:-8932}:8932"` (container ports fixed), env
  `ConnectionStrings__Pho=Data Source=/data/pho.db`, `Pho__PathBase=${PHO_PATH_BASE:-}`, named volume
  `pho-data:/data`, `restart: unless-stopped`, healthcheck.
- Compose file format **3.7**, the highest legacy docker-compose **v1.24.1** supports, so it runs
  unchanged on Compose v1 and v2. Uses only `${VAR:-default}`, top-level named volumes and
  `healthcheck` with `start_period`.
- Data survives restarts and `docker compose down`; `down -v` deletes the volume.
- Dockerfile: SDK 10.0 build stage restores with only the three `src/*.csproj` copied (layer
  caching), then `COPY . .` and `dotnet publish src/Pho.Web/Pho.Web.csproj -c Release -o /app`.
  **Never use `--no-restore`**: after a csproj-only restore the static-web-assets pipeline emits an
  empty manifest, `_framework/blazor.web.js` is never published and the UI never boots (reproduces
  only in the Docker/Linux build). Runtime stage aspnet 10.0, `WORKDIR /app` (content root), installs
  `curl` for the healthcheck, `ASPNETCORE_URLS=""`, `Pho__AdminPort=8931`, `Pho__MockPort=8932`,
  `ConnectionStrings__Pho="Data Source=/data/pho.db"`, `EXPOSE 8931 8932`, `VOLUME /data`. The host
  serves assets via `app.UseStaticFiles()`. After build/asset changes rebuild
  (`docker-compose build`, `--no-cache` if in doubt); `up -d` alone reuses a stale image.
- `install.sh` (Linux): detects `docker compose` v2 or `docker-compose` v1; prompts for admin and
  mock **host** ports (Enter = 8931/8932; validates 1-65535; refuses equal ports) and an optional
  admin sub-path (`PHO_PATH_BASE`); fetches source if not in a checkout (git clone/update, or
  `curl`/`wget` + `tar` without git); writes `.env` (`PHO_ADMIN_PORT`, `PHO_MOCK_PORT`,
  `PHO_PATH_BASE`); runs `docker compose up -d --build`. Safe to re-run.

### Health check

`AddHealthChecks()` + `MapHealthChecks("/health")` on the admin port returns `200 Healthy`. The
compose healthcheck is `["CMD", "curl", "-fsS", "http://localhost:8931/health"]` (interval 30s,
timeout 3s, retries 3, start_period 10s). No broader metrics surface in v1. Covered by
`Health_endpoint_reports_healthy`.

### Visual design mechanism

- No component library; hand-written CSS in the root layout (`App.razor`).
- Colors are CSS custom properties `--bg`, `--fg`, `--border`, `--muted`, `--accent`, `--err`.
- Theme: `prefers-color-scheme` gives the default; an explicit choice sets `data-theme` on the root
  element (overrides it), persisted in `localStorage` key `pho-theme`; an inline script applies it
  before first render; "System" removes both (`phoSetTheme`).
- Unsaved-changes guard: in-app navigation via `NavigationManager.RegisterLocationChangingHandler`;
  reload/close via a `beforeunload` handler toggled by `phoSetUnsaved`.
- Tree keyboard: `phoTree.capture` stops page scroll for arrows/Home/End/space; `phoTree.reveal`
  scrolls the active row into view.

## TODO

Work still to be done is listed in [`TODO.md`](TODO.md), with each item's details in
`TODO/<number>-<title>.md`. New feature ideas get the next number (highest + 1) and a
detail file. When an item is fully implemented, describe the behavior in the spec,
remove it from `TODO.md`, delete its detail file, and ask whether to renumber.

## Lessons for shared skills

- 2026-12-12 · dotnet-mcp · The official C# MCP SDK (`ModelContextProtocol.AspNetCore` 2.4.x) defaults `HttpServerTransportOptions.Stateless` to true as of the 2026-07-28 protocol revision (sessions removed from Streamable HTTP), so `notifications/resources/updated` and other server-initiated messages are unavailable unless you opt back into sessions for legacy clients; design resources as pull-only. Evidence: `HttpServerTransportOptions.Stateless` XML docs in ModelContextProtocol.AspNetCore 2.4.1; `src/Pho.Web/Mcp/McpJson.cs`.
- 2026-12-12 · dotnet-mcp · Throwing `ModelContextProtocol.McpException` from a tool method returns a normal tool result with `isError: true` and the exception message (the model sees it and can self-correct); other exceptions are reported with a generic message. Map domain validation exceptions to `McpException` at the tool boundary. Evidence: `McpException` XML docs in ModelContextProtocol.Core 2.4.1; `src/Pho.Web/Mcp/PhoTools.cs` `Guard`.
