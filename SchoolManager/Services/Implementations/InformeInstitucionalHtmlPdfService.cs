using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using PuppeteerSharp;
using PuppeteerSharp.Media;
using SchoolManager.Services.Interfaces;
using System.Runtime.InteropServices;

namespace SchoolManager.Services.Implementations;

public class InformeInstitucionalHtmlPdfService : IInformeInstitucionalHtmlPdfService
{
    private static readonly SemaphoreSlim LaunchGate = new(1, 1);
    private static IBrowser? SharedBrowser;
    private static string? CachedExecutablePath;

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<InformeInstitucionalHtmlPdfService> _logger;

    public InformeInstitucionalHtmlPdfService(
        IHttpContextAccessor httpContextAccessor,
        ILogger<InformeInstitucionalHtmlPdfService> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<byte[]> GenerarPdfDesdeUrlAsync(string urlAbsoluta, bool landscape = true)
    {
        return await RenderWithBrowserAsync(async page =>
        {
            await ApplyRequestCookiesAsync(page);
            await page.GoToAsync(urlAbsoluta, new NavigationOptions
            {
                WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded },
                Timeout = 90_000
            });
            return await RenderPdfAsync(page, landscape);
        });
    }

    public async Task<byte[]> GenerarPdfDesdeHtmlAsync(string html, bool landscape = true)
    {
        return await RenderWithBrowserAsync(async page =>
        {
            await page.SetContentAsync(html, new NavigationOptions
            {
                WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded },
                Timeout = 90_000
            });
            return await RenderPdfAsync(page, landscape);
        });
    }

    private async Task<byte[]> RenderWithBrowserAsync(Func<IPage, Task<byte[]>> render)
    {
        var browser = await GetBrowserAsync();
        try
        {
            await using var page = await browser.NewPageAsync();
            return await render(page);
        }
        catch (Exception ex) when (SharedBrowser == null || SharedBrowser.IsClosed)
        {
            _logger.LogWarning(ex, "El navegador del PDF institucional se cerró. Se abre de nuevo.");
            browser = await GetBrowserAsync();
            await using var page = await browser.NewPageAsync();
            return await render(page);
        }
    }

    public static Task PrepararAsync() => GetBrowserAsync();

    private static async Task<IBrowser> GetBrowserAsync()
    {
        if (SharedBrowser is { IsClosed: false })
            return SharedBrowser;

        await LaunchGate.WaitAsync();
        try
        {
            if (SharedBrowser is { IsClosed: false })
                return SharedBrowser;

            var executablePath = await ResolveChromiumExecutablePathAsync();
            SharedBrowser = await Puppeteer.LaunchAsync(CreateLaunchOptions(executablePath));
            return SharedBrowser;
        }
        finally
        {
            LaunchGate.Release();
        }
    }

    private static LaunchOptions CreateLaunchOptions(string? executablePath)
    {
        var launchOpts = new LaunchOptions
        {
            Headless = true,
            Args = new[] { "--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage" }
        };
        if (!string.IsNullOrEmpty(executablePath))
            launchOpts.ExecutablePath = executablePath;
        return launchOpts;
    }

    private static async Task<byte[]> RenderPdfAsync(IPage page, bool landscape)
    {
        await page.EvaluateExpressionAsync("document.fonts.ready");

        return await page.PdfDataAsync(new PdfOptions
        {
            Landscape = landscape,
            PrintBackground = true,
            PreferCSSPageSize = true,
            Width = landscape ? null : "8.5in",
            Height = landscape ? null : "14in",
            MarginOptions = new MarginOptions
            {
                Top = "6mm",
                Bottom = "6mm",
                Left = "5mm",
                Right = "5mm"
            }
        });
    }

    private async Task ApplyRequestCookiesAsync(IPage page)
    {
        var ctx = _httpContextAccessor.HttpContext;
        if (ctx?.Request.Cookies == null || ctx.Request.Host.Value == null)
            return;

        var cookies = ctx.Request.Cookies
            .Where(c => !string.IsNullOrEmpty(c.Value))
            .Select(c => new CookieParam
            {
                Name = c.Key,
                Value = c.Value,
                Domain = ctx.Request.Host.Host,
                Path = "/"
            })
            .ToArray();

        if (cookies.Length > 0)
            await page.SetCookieAsync(cookies);
    }

    private static async Task<string?> ResolveChromiumExecutablePathAsync()
    {
        if (CachedExecutablePath != null)
            return CachedExecutablePath.Length == 0 ? null : CachedExecutablePath;

        var resolved = await FindChromiumExecutableAsync();
        CachedExecutablePath = resolved ?? "";
        return resolved;
    }

    private static async Task<string?> FindChromiumExecutableAsync()
    {
        var candidates = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? new[]
            {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
                Environment.GetEnvironmentVariable("PUPPETEER_EXECUTABLE_PATH") ?? ""
            }
            : new[]
            {
                Environment.GetEnvironmentVariable("PUPPETEER_EXECUTABLE_PATH") ?? "",
                "/usr/bin/chromium",
                "/usr/bin/chromium-browser",
                "/usr/bin/google-chrome"
            };

        foreach (var path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return path;
        }

        try
        {
            var fetcher = new BrowserFetcher();
            var result = await fetcher.DownloadAsync();
            return result.GetExecutablePath();
        }
        catch
        {
            return null;
        }
    }
}

public sealed class InformeInstitucionalPdfWarmup : IHostedService
{
    private readonly ILogger<InformeInstitucionalPdfWarmup> _logger;

    public InformeInstitucionalPdfWarmup(ILogger<InformeInstitucionalPdfWarmup> logger)
    {
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await InformeInstitucionalHtmlPdfService.PrepararAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo preparar el navegador del PDF institucional.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
