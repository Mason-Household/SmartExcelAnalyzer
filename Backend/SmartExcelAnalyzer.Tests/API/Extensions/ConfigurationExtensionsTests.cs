using API.Extensions;
using Microsoft.Extensions.Configuration;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Cors.Infrastructure;

namespace SmartExcelAnalyzer.Tests.API.Extensions;

public class ConfigurationExtensionsTests
{
    [Fact]
    public void ConfigureEnvironmentVariables_ShouldNotThrowException()
    {
        var builder = WebApplication.CreateBuilder();

        var exception = Record.Exception(() => builder.AddSmartExcelFileAnalyzerVariables());
        exception.Should().BeNull();
    }

    [Fact]
    public void ConfigureLogging_ShouldAddLoggingServices()
    {
        var builder = WebApplication.CreateBuilder();

        builder.ConfigureLogging();

        var serviceProvider = builder.Services.BuildServiceProvider();
        var loggerFactory = serviceProvider.GetService<ILoggerFactory>();
        loggerFactory.Should().NotBeNull();
    }

    [Fact]
    public void ConfigureHttpClient_ShouldAddHttpClient()
    {
        var builder = WebApplication.CreateBuilder();

        builder.ConfigureHttpClient();

        var serviceProvider = builder.Services.BuildServiceProvider();
        var httpClientFactory = serviceProvider.GetService<IHttpClientFactory>();
        httpClientFactory.Should().NotBeNull();
    }

    [Fact]
    public void ConfigureApiAccess_ShouldConfigureControllers()
    {
        var builder = WebApplication.CreateBuilder();

        builder.ConfigureApiAccess();

        var serviceProvider = builder.Services.BuildServiceProvider();
        var corsService = serviceProvider.GetService<ICorsService>();
        corsService.Should().NotBeNull();
    }

    [Fact]
    public void GetAllowedOrigins_WithNoConfiguration_ReturnsLocalDefaults()
    {
        var configuration = new ConfigurationBuilder().Build();

        var origins = ProgramExtensions.GetAllowedOrigins(configuration);

        origins.Should().BeEquivalentTo(ProgramExtensions.ConfigurationConstants.DefaultAllowedOrigins);
        origins.Should().NotContain("*");
    }

    [Fact]
    public void GetAllowedOrigins_WithConfiguredOrigins_ReturnsOnlyThose()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://app.example.com"
            })
            .Build();

        var origins = ProgramExtensions.GetAllowedOrigins(configuration);

        origins.Should().Equal("https://app.example.com");
    }
}
