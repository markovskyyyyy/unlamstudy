using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using UnlamStudy.Api.Configuration;
using IPNetwork = System.Net.IPNetwork;

namespace UnlamStudy.Api.Tests.Configuration;

public class ForwardedHeadersConfigurationTests
{
    private static IConfiguration BuildConfiguration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

    [Fact]
    public void Read_WhenProductionWithoutConfiguration_ShouldUsePermissiveFallback()
    {
        var setup = ForwardedHeadersConfiguration.Read(
            BuildConfiguration(new Dictionary<string, string?>()),
            isDevelopment: false);

        setup.ExplicitlyConfigured.Should().BeFalse();
        setup.UsedPermissiveFallback.Should().BeTrue();
        setup.KnownProxies.Should().BeEmpty();
        setup.KnownIPNetworks.Should().BeEmpty();

        var options = new ForwardedHeadersOptions();
        setup.ApplyTo(options);

        options.ForwardedHeaders.Should().Be(
            ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.ForwardLimit.Should().Be(1);
        options.KnownProxies.Should().BeEmpty();
        options.KnownIPNetworks.Should().BeEmpty();
    }

    [Fact]
    public void Read_WhenDevelopmentWithoutConfiguration_ShouldKeepDefaultLoopbackTrust()
    {
        var setup = ForwardedHeadersConfiguration.Read(
            BuildConfiguration(new Dictionary<string, string?>()),
            isDevelopment: true);

        setup.ExplicitlyConfigured.Should().BeFalse();
        setup.UsedPermissiveFallback.Should().BeFalse();
        setup.KnownProxies.Should().BeEmpty();
        setup.KnownIPNetworks.Should().BeEmpty();

        var options = new ForwardedHeadersOptions();
        var defaultProxies = options.KnownProxies.ToArray();
        var defaultNetworks = options.KnownIPNetworks.ToArray();

        setup.ApplyTo(options);

        options.KnownProxies.Should().Equal(defaultProxies);
        options.KnownIPNetworks.Should().Equal(defaultNetworks);
        options.KnownProxies.Should().Contain(IPAddress.IPv6Loopback);
        options.ForwardLimit.Should().Be(1);
    }

    [Fact]
    public void Read_WhenListsAreDelimitedByCommasAndSemicolons_ShouldParseAndReplaceDefaults()
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [ForwardedHeadersConfiguration.KnownProxiesKey] =
                " 10.0.0.1 , 10.0.0.2 ; 2001:db8::1 ",
            [ForwardedHeadersConfiguration.KnownIPNetworksKey] =
                "10.0.0.0/8; 192.168.0.0/16, 2001:db8::/32"
        });

        var setup = ForwardedHeadersConfiguration.Read(configuration, isDevelopment: false);

        setup.ExplicitlyConfigured.Should().BeTrue();
        setup.UsedPermissiveFallback.Should().BeFalse();
        setup.KnownProxies.Should().Equal(
            IPAddress.Parse("10.0.0.1"),
            IPAddress.Parse("10.0.0.2"),
            IPAddress.Parse("2001:db8::1"));
        setup.KnownIPNetworks.Should().HaveCount(3);

        var options = new ForwardedHeadersOptions();
        setup.ApplyTo(options);

        options.ForwardedHeaders.Should().Be(
            ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.ForwardLimit.Should().Be(1);
        options.KnownProxies.Should().Equal(setup.KnownProxies);
        options.KnownProxies.Should().NotContain(IPAddress.IPv6Loopback);
        options.KnownIPNetworks.Should().Equal(setup.KnownIPNetworks);
        options.KnownIPNetworks.Should().NotContain(network =>
            network.BaseAddress.Equals(IPAddress.Parse("127.0.0.1")) && network.PrefixLength == 8);
    }

    [Fact]
    public void Read_WhenListsUseIndexedKeys_ShouldParseAllChildren()
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [ForwardedHeadersConfiguration.KnownProxiesKey + ":0"] = "10.0.0.10",
            [ForwardedHeadersConfiguration.KnownProxiesKey + ":1"] = "10.0.0.11",
            [ForwardedHeadersConfiguration.KnownIPNetworksKey + ":0"] = "172.16.0.0/12",
            [ForwardedHeadersConfiguration.KnownIPNetworksKey + ":1"] = "203.0.113.0/24"
        });

        var setup = ForwardedHeadersConfiguration.Read(configuration, isDevelopment: false);

        setup.ExplicitlyConfigured.Should().BeTrue();
        setup.KnownProxies.Should().Equal(
            IPAddress.Parse("10.0.0.10"),
            IPAddress.Parse("10.0.0.11"));
        setup.KnownIPNetworks.Should().Equal(
            IPNetwork.Parse("172.16.0.0/12"),
            IPNetwork.Parse("203.0.113.0/24"));

        var options = new ForwardedHeadersOptions();
        setup.ApplyTo(options);

        options.KnownProxies.Should().Equal(setup.KnownProxies);
        options.KnownIPNetworks.Should().Equal(setup.KnownIPNetworks);
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("10.0.0.0/8")]
    public void Read_WhenProxyIsInvalid_ShouldThrowInvalidOperationException(string proxy)
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [ForwardedHeadersConfiguration.KnownProxiesKey] = proxy
        });

        var act = () => ForwardedHeadersConfiguration.Read(configuration, isDevelopment: true);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ForwardedHeadersConfiguration.KnownProxiesKey}*");
    }

    [Theory]
    [InlineData("not-a-network")]
    [InlineData("10.0.0.1/999")]
    public void Read_WhenNetworkIsInvalid_ShouldThrowInvalidOperationException(string network)
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [ForwardedHeadersConfiguration.KnownIPNetworksKey] = network
        });

        var act = () => ForwardedHeadersConfiguration.Read(configuration, isDevelopment: true);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ForwardedHeadersConfiguration.KnownIPNetworksKey}*");
    }

    [Theory]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    public void Read_WhenNetworkPrefixIsZero_ShouldThrowInvalidOperationException(string network)
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            [ForwardedHeadersConfiguration.KnownIPNetworksKey] = network
        });

        var act = () => ForwardedHeadersConfiguration.Read(configuration, isDevelopment: true);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*no puede usar prefijo /0*");
    }
}
