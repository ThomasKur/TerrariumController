using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TerrariumController.Components.Shared;
using TerrariumController.Models;

namespace TerrariumController.Tests;

public sealed class DashboardDisplayTests
{
    [Fact]
    public async Task SensorRow_ShowsThresholdWithoutEditingControl()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SensorRow.TemperatureThresholdC)] = 27.5m
            });
            var output = await renderer.RenderComponentAsync<SensorRow>(parameters);
            return output.ToHtmlString();
        });

        Assert.Contains("Temperature threshold", html);
        Assert.Contains("27.5 C", html);
        Assert.DoesNotContain("<input", html);
    }

    [Theory]
    [InlineData(true, "daylight-sun", "Day")]
    [InlineData(false, "daylight-moon", "Night")]
    public async Task DaylightStatus_ShowsSymbolForRelayState(bool isOn, string iconClass, string label)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(DaylightStatus.RelayState)] = new LiveRelayState { RelayId = 4, IsOn = isOn }
            });
            var output = await renderer.RenderComponentAsync<DaylightStatus>(parameters);
            return output.ToHtmlString();
        });

        Assert.Contains(iconClass, html);
        Assert.Contains($">{label}</span>", html);
    }

    [Fact]
    public async Task DaylightStatus_ShowsUnavailableWhenRelayStateIsMissing()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<DaylightStatus>();
            return output.ToHtmlString();
        });

        Assert.Contains("Daylight status unavailable", html);
        Assert.DoesNotContain("<svg", html);
    }

    [Fact]
    public async Task DaylightStatus_InlineShowsNightWithoutPanelHeading()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(DaylightStatus.RelayState)] = new LiveRelayState { RelayId = 4, IsOn = false },
                [nameof(DaylightStatus.Inline)] = true
            });
            var output = await renderer.RenderComponentAsync<DaylightStatus>(parameters);
            return output.ToHtmlString();
        });

        Assert.Contains("nav-daylight", html);
        Assert.Contains("daylight-moon", html);
        Assert.DoesNotContain("<h3>", html);
    }
}
