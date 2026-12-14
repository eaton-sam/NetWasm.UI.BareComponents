using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["text/javascript", "application/wasm"]);
});

var app = builder.Build();

app.UseResponseCompression();

if (app.Environment.IsDevelopment())
{
    // Live reload: a change in the client rebuilds it and reloads the browser, keeping signal and form state.
    app.UseNetWasmUIDevServer();
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

// Unknown API paths are 404s, not client routes.
app.MapFallback("/api/{**path}", () => Results.NotFound());

// The NetWasm.UI client (NetWasmUIClientProject in BareComponents.Server.csproj): its files, and a page for every
// other path. The browser app renders into #app.
app.MapNetWasmUI();

app.Run();
