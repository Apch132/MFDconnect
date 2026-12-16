using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;

namespace MFDConnect.Core.Tests;

public sealed class CompositionRootTests
{
    [Fact]
    public void BuildServiceProvider_WithCoreRegistrations_Succeeds()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.NotNull(provider);
    }

    [Fact]
    public void ProductInfo_ExposesBootstrapIdentity()
    {
        Assert.Equal("MFDConnect", ProductInfo.Name);
        Assert.Equal("1.0.0", ProductInfo.Version);
        Assert.False(string.IsNullOrWhiteSpace(ProductInfo.BootstrapStatus));
    }
}
