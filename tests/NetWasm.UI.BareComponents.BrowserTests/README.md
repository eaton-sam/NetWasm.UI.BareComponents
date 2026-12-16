# Browser tests (Playwright)

End-to-end tests that exercise the published docs site in a real Chromium. They catch what the
in-memory DOM tests cannot: layout, pointer gestures, overlay placement, focus behavior, ARIA
updates and console/network errors.

## Prerequisites

- .NET 10 SDK (the repository `global.json` pin).
- A Chromium browser. Either install the Playwright-managed one with the script the NuGet package
  restores into the build output:

  ```shell
  dotnet build tests/NetWasm.UI.BareComponents.BrowserTests
  pwsh tests/NetWasm.UI.BareComponents.BrowserTests/bin/Debug/net10.0/playwright.ps1 install chromium
  ```

  (Use `bin/Release/net10.0` after a Release build. On Linux/macOS run
  `./bin/Debug/net10.0/playwright.sh install chromium`.)

  Or point at an existing Chromium/Chrome executable with an environment variable:

  ```powershell
  $env:PLAYWRIGHT_CHROMIUM = "C:\path\to\chrome.exe"
  ```

No npm is needed: Playwright is the `Microsoft.Playwright` NuGet package and its driver comes with
the test build (the browser download script is inside the package).

## Running

```shell
dotnet test tests/NetWasm.UI.BareComponents.BrowserTests -c Release
```

On the first test of a run the fixture publishes the docs site in Release to a temp folder with
`dotnet publish site -c Release`, starts an in-process `HttpListener` static server (SPA fallback
and correct `.wasm`/`.mjs`/`.js`/`.css`/`.json` MIME types) on a free loopback port, and launches
headless Chromium. Each test gets a fresh browser context and page; the suite runs serially.

To reuse an existing site publish (much faster while iterating):

```powershell
dotnet publish site -c Release -o artifacts/site-publish
$env:BC_SITE_PUBLISH = "artifacts/site-publish"
dotnet test tests/NetWasm.UI.BareComponents.BrowserTests -c Release
```

Environment variables:

| Variable | Purpose |
| --- | --- |
| `PLAYWRIGHT_CHROMIUM` | Path to an existing Chromium/Chrome executable. When unset, the Playwright-managed Chromium is used. |
| `BC_SITE_PUBLISH` | Serve an existing site publish directory instead of publishing a fresh one. |
| `BC_HEADED` | `1` shows the browser window instead of running headless, so you can watch the tests. |
| `BC_SLOWMO` | Milliseconds to slow each browser action down (e.g. `250`), useful together with `BC_HEADED`. |

To watch a subset in a visible browser:

```powershell
$env:BC_HEADED = "1"; $env:BC_SLOWMO = "250"
dotnet test tests/NetWasm.UI.BareComponents.BrowserTests -c Release --filter "FullyQualifiedName~ButtonBrowserTests|FullyQualifiedName~DialogBrowserTests"
```

## Layout

- `SiteFixture.cs` — publish/server/browser fixture shared by the `Browser` collection, plus the
  static `HttpListener` server and MIME table.
- `BrowserPage.cs` — per-test context wrapper that records console errors, uncaught page errors,
  failed requests and HTTP 4xx/5xx responses, and provides the interaction helpers (`ClickAsync`,
  `HoverAsync`, `PressAsync`, `TypeAsync`, `DragAsync`, `OpenOverlayAsync`, `ExpectFocusedAsync`,
  `ExpectAttributeAsync`, `RectAsync`) and `AssertNoErrors()`. Every test calls `AssertNoErrors()`.
- `BrowserTestCatalog.cs` — every family slug the site lists; the coverage guard test reads
  `/components` in the browser and fails if a family is missing from the catalog (or stale).
- `SmokeTests.cs` — smoke tests for `/`, `/components`, `/api` and `/components/button`, and the
  coverage guard.
- `ContextMenuBrowserTests.cs`, `DrawerBrowserTests.cs`, `OverlayFlashBrowserTests.cs` — the
  known issues from `BROWSER_TEST_PLAN.md` (milestone 2), each reproduced against the live site.
