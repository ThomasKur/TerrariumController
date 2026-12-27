using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TerrariumController.Components.Pages;
using TerrariumController.Components.Shared;
using TerrariumController.Services;

namespace TerrariumController.Tests;

public sealed class CameraFeedTests
{
    [Theory]
    [InlineData("http://terrarium.local:5000/", "http://localhost:8080/", "http://terrarium.local:8080/")]
    [InlineData("http://192.168.1.12:5000/", "http://127.0.0.1:8081/stream?quality=1", "http://192.168.1.12:8081/stream?quality=1")]
    [InlineData("http://[2001:db8::1]:5000/", "http://[::1]:8080/", "http://[2001:db8::1]:8080/")]
    [InlineData("http://terrarium.local:5000/", "http://camera.local:8080/", "http://camera.local:8080/")]
    [InlineData("http://localhost:5000/", "http://localhost:8080/", "http://localhost:8080/")]
    public async Task CameraFeed_ResolvesLoopbackForDashboardHost(string baseUri, string streamUrl, string expectedUrl)
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<NavigationManager>(new TestNavigationManager(baseUri))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(CameraFeed.StreamUrl)] = streamUrl
            });
            var output = await renderer.RenderComponentAsync<CameraFeed>(parameters);
            return output.ToHtmlString();
        });

        Assert.Contains($"src=\"{expectedUrl}\"", html);
        Assert.Contains("href=\"/camera\"", html);
    }

    [Theory]
    [InlineData("http://localhost:8080/", "http://terrarium.local:8080/")]
    [InlineData("http://camera.local:8080/", "http://camera.local:8080/")]
    public async Task CameraPage_ShowsConfiguredStreamAndZoomControls(string streamUrl, string expectedUrl)
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<NavigationManager>(new TestNavigationManager("http://terrarium.local:5000/"))
            .AddSingleton<ICameraService>(new TestCameraService(streamUrl))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<Camera>();
            return output.ToHtmlString();
        });

        Assert.Contains($"src=\"{expectedUrl}\"", html);
        Assert.Contains("id=\"camera-zoom\"", html);
        Assert.Contains("width: 100%", html);
        Assert.DoesNotContain("href=\"/camera\"", html);
    }

    [Fact]
    public async Task CameraPage_ReportsMissingUrlWithoutZoomControls()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<NavigationManager>(new TestNavigationManager("http://terrarium.local:5000/"))
            .AddSingleton<ICameraService>(new TestCameraService(string.Empty))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<Camera>();
            return output.ToHtmlString();
        });

        Assert.Contains("No camera URL configured.", html);
        Assert.DoesNotContain("id=\"camera-zoom\"", html);
    }

    [Fact]
    public async Task SettingsPage_ShowsCameraUrlButNotUnusedStreamParameters()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ISettingsService>(new TestSettingsService())
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<TerrariumController.Components.Pages.Settings>();
            return output.ToHtmlString();
        });

        Assert.Contains("Camera URL", html);
        Assert.DoesNotContain("Camera width", html);
        Assert.DoesNotContain("Camera height", html);
        Assert.DoesNotContain("Camera fps", html);
    }

    private sealed class TestSettingsService : ISettingsService
    {
        public Task<TerrariumController.Models.Settings> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new TerrariumController.Models.Settings());
        public Task UpdateAsync(TerrariumController.Models.Settings settings, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<long> GetDatabaseSizeBytesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0L);
        public Task CompactDatabaseAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class TestCameraService(string streamUrl) : ICameraService
    {
        public Task<string> GetStreamUrlAsync(CancellationToken cancellationToken = default) => Task.FromResult(streamUrl);
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string baseUri)
        {
            Initialize(baseUri, baseUri);
        }

        protected override void NavigateToCore(string uri, bool forceLoad)
        {
            throw new NotSupportedException();
        }
    }
}
