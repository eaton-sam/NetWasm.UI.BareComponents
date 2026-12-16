using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Shared per test collection: publishes the docs site once (or reuses <c>BC_SITE_PUBLISH</c>),
/// serves it from an in-process <see cref="HttpListener"/> with SPA fallback and correct MIME
/// types, and launches one headless Chromium for every browser test.
/// </summary>
public sealed class SiteFixture : IAsyncLifetime
{
    private HttpListener? listener;
    private CancellationTokenSource? serverCancellation;
    private Task? serverLoop;
    private IPlaywright? playwright;
    private IBrowser? browser;
    private string publishDirectory = "";
    private bool ownsPublish;

    /// <summary>Root URL of the local static server, without a trailing slash.</summary>
    public string BaseUrl { get; private set; } = "";

    /// <summary>The directory served as the site.</summary>
    public string PublishDirectory => publishDirectory;

    /// <summary>The Chromium executable the browser launched, or <c>"Playwright-managed"</c>.</summary>
    public string BrowserExecutable { get; private set; } = "Playwright-managed";

    /// <summary>Publishes the site (once per run), starts the static server and launches Chromium.</summary>
    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("BC_SITE_PUBLISH");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            publishDirectory = Path.GetFullPath(configured);
            if (!Directory.Exists(publishDirectory))
            {
                throw new InvalidOperationException($"BC_SITE_PUBLISH points at a directory that does not exist: {publishDirectory}");
            }
        }
        else
        {
            publishDirectory = await PublishSiteAsync();
            ownsPublish = true;
        }

        var port = GetFreePort();
        BaseUrl = "http://127.0.0.1:" + port;
        StartServer(port);

        playwright = await Playwright.CreateAsync();
        var executable = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM");
        if (!string.IsNullOrWhiteSpace(executable))
        {
            BrowserExecutable = executable;
        }

        // Watch the tests run: BC_HEADED=1 shows the browser and BC_SLOWMO=<ms> slows each action.
        var headed = Environment.GetEnvironmentVariable("BC_HEADED") == "1";
        var slowMo = int.TryParse(Environment.GetEnvironmentVariable("BC_SLOWMO"), out var delay) ? delay : 0;
        browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = !headed,
            SlowMo = slowMo,
            ExecutablePath = string.IsNullOrWhiteSpace(executable) ? null : executable,
        });
    }

    /// <summary>Opens a fresh browser context and page, navigates to <paramref name="path"/> and waits for the app to render.</summary>
    /// <param name="path">The site path (for example <c>/components/button</c>).</param>
    public async Task<BrowserPage> OpenAsync(string path)
    {
        if (browser is null)
        {
            throw new InvalidOperationException("The site fixture has not finished starting.");
        }

        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
        });
        var page = await context.NewPageAsync();
        var browserPage = new BrowserPage(this, context, page);
        await browserPage.OpenAsync(path);
        return browserPage;
    }

    /// <summary>Stops the server and browser and removes the temporary publish output.</summary>
    public async Task DisposeAsync()
    {
        if (browser is not null)
        {
            try
            {
                await browser.CloseAsync();
            }
            catch
            {
                // The browser may already be gone after a failed launch/run; cleanup must still continue.
            }

            await browser.DisposeAsync();
            browser = null;
        }

        if (playwright is not null)
        {
            playwright.Dispose();
            playwright = null;
        }

        if (serverCancellation is not null)
        {
            serverCancellation.Cancel();
        }

        if (listener is not null)
        {
            try
            {
                listener.Stop();
            }
            catch
            {
                // Already stopped.
            }

            listener.Close();
            listener = null;
        }

        if (serverLoop is not null)
        {
            try
            {
                await serverLoop;
            }
            catch
            {
                // The loop ends when the listener stops.
            }

            serverLoop = null;
        }

        if (ownsPublish && !string.IsNullOrEmpty(publishDirectory) && Directory.Exists(publishDirectory))
        {
            try
            {
                Directory.Delete(publishDirectory, recursive: true);
            }
            catch
            {
                // A best-effort cleanup of the temp folder; a locked file must not fail the run.
            }
        }
    }

    private static int GetFreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static async Task<string> PublishSiteAsync()
    {
        var repoRoot = FindRepoRoot();
        var siteProject = Path.Combine(repoRoot, "site", "NetWasm.UI.BareComponents.Site.csproj");
        if (!File.Exists(siteProject))
        {
            throw new InvalidOperationException($"Could not find the docs site project at {siteProject}.");
        }

        var output = Path.Combine(Path.GetTempPath(), "bc-browser-tests", "site-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);

        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("publish");
        startInfo.ArgumentList.Add(siteProject);
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("Release");
        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(output);
        startInfo.ArgumentList.Add("--nologo");
        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add("minimal");

        using var process = new Process { StartInfo = startInfo };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                "dotnet publish site failed with exit code " + process.ExitCode + ":\n" + stdout + "\n" + stderr);
        }

        return output;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NetWasm.UI.BareComponents.slnx")) ||
                File.Exists(Path.Combine(dir.FullName, "BROWSER_TEST_PLAN.md")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root from " + AppContext.BaseDirectory);
    }

    private void StartServer(int port)
    {
        listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        listener.Start();
        serverCancellation = new CancellationTokenSource();
        serverLoop = Task.Run(async () =>
        {
            while (!serverCancellation.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                _ = Task.Run(() => Serve(context));
            }
        });
    }

    private void Serve(HttpListenerContext context)
    {
        try
        {
            var relative = Uri.UnescapeDataString(context.Request.Url?.AbsolutePath ?? "/");
            var resolved = ResolvePath(relative);
            if (resolved is null)
            {
                context.Response.StatusCode = 404;
                context.Response.Close();
                return;
            }

            var bytes = File.ReadAllBytes(resolved);
            context.Response.StatusCode = 200;
            context.Response.ContentType = MimeType(resolved);
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }
        catch (HttpListenerException)
        {
            // The browser navigated away or closed the page while a request was in flight.
        }
        catch (IOException)
        {
            // Same: client aborted the connection.
        }
        catch (ObjectDisposedException)
        {
            // Server stopped.
        }
        catch (Exception)
        {
            // Never leave a request hanging: close it with 500.
            try
            {
                if (context.Response.OutputStream.CanWrite)
                {
                    context.Response.StatusCode = 500;
                }

                context.Response.Close();
            }
            catch
            {
                // The connection is already gone.
            }
        }
    }

    private string? ResolvePath(string relative)
    {
        var root = Path.GetFullPath(publishDirectory);
        var trimmed = relative.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(root, trimmed));
        if (candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(candidate))
        {
            return candidate;
        }

        // SPA fallback: routes have no file extension. A missing asset with an extension is a real 404.
        var extension = Path.GetExtension(relative);
        if (extension.Length == 0)
        {
            var index = Path.Combine(root, "index.html");
            return File.Exists(index) ? index : null;
        }

        return null;
    }

    private static string MimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".mjs" => "text/javascript; charset=utf-8",
        ".json" => "application/json; charset=utf-8",
        ".wasm" => "application/wasm",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".ico" => "image/x-icon",
        ".txt" => "text/plain; charset=utf-8",
        ".map" => "application/json; charset=utf-8",
        ".woff2" => "font/woff2",
        _ => "application/octet-stream",
    };
}

/// <summary>Marks the collection that shares one <see cref="SiteFixture"/>.</summary>
[CollectionDefinition("Browser")]
public sealed class BrowserCollection : ICollectionFixture<SiteFixture>
{
}
