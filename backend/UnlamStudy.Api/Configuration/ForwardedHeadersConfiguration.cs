using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using IPNetwork = System.Net.IPNetwork;

namespace UnlamStudy.Api.Configuration;

/// <summary>
/// Resultado de leer y validar la configuración de proxies confiables para
/// <c>ForwardedHeaders</c>. Se calcula una sola vez al arrancar para que una
/// configuración inválida detenga el inicio en lugar de fallar en la primera petición.
/// </summary>
public sealed record ForwardedHeadersSetup(
    bool ExplicitlyConfigured,
    bool UsedPermissiveFallback,
    IReadOnlyList<IPAddress> KnownProxies,
    IReadOnlyList<IPNetwork> KnownIPNetworks)
{
    public void ApplyTo(ForwardedHeadersOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Render (y la mayoría de los proxies) agregan un único salto X-Forwarded-For/Proto.
        // Mantener ForwardLimit = 1 evita confiar en una cadena de proxies arbitrariamente larga.
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;

        if (ExplicitlyConfigured)
        {
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();

            foreach (var proxy in KnownProxies)
            {
                options.KnownProxies.Add(proxy);
            }

            foreach (var network in KnownIPNetworks)
            {
                options.KnownIPNetworks.Add(network);
            }

            return;
        }

        if (UsedPermissiveFallback)
        {
            // Fallback explícito para despliegues existentes en Render sin variables de proxy:
            // reproduce el comportamiento anterior (confiar en el proxy inmediato) para no
            // romper el login ni el rate limiting por IP. En producción conviene configurar
            // ForwardedHeaders__KnownProxies o ForwardedHeaders__KnownIPNetworks.
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
        }

        // En Development sin configuración se conservan los defaults loopback de ASP.NET Core.
    }
}

public static class ForwardedHeadersConfiguration
{
    public const string SectionName = "ForwardedHeaders";
    public const string KnownProxiesKey = SectionName + ":KnownProxies";
    public const string KnownIPNetworksKey = SectionName + ":KnownIPNetworks";

    public static ForwardedHeadersSetup Read(IConfiguration configuration, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var proxyTokens = ReadList(configuration, KnownProxiesKey);
        var networkTokens = ReadList(configuration, KnownIPNetworksKey);

        var knownProxies = proxyTokens.Select(ParseProxy).ToList();
        var knownNetworks = networkTokens.Select(ParseNetwork).ToList();
        var explicitlyConfigured = proxyTokens.Count > 0 || networkTokens.Count > 0;

        return new ForwardedHeadersSetup(
            explicitlyConfigured,
            UsedPermissiveFallback: !explicitlyConfigured && !isDevelopment,
            knownProxies,
            knownNetworks);
    }

    private static IReadOnlyList<string> ReadList(IConfiguration configuration, string key)
    {
        var values = new List<string>();

        var direct = configuration[key];
        if (!string.IsNullOrWhiteSpace(direct))
        {
            values.Add(direct);
        }

        foreach (var child in configuration.GetSection(key).GetChildren())
        {
            if (!string.IsNullOrWhiteSpace(child.Value))
            {
                values.Add(child.Value);
            }
        }

        return values
            .SelectMany(value => value.Split(
                new[] { ',', ';' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(value => value.Length > 0)
            .ToList();
    }

    private static IPAddress ParseProxy(string token)
    {
        if (!IPAddress.TryParse(token, out var address))
        {
            throw new InvalidOperationException(
                $"Configuración inválida en '{KnownProxiesKey}': '{token}' no es una dirección IP válida.");
        }

        return address;
    }

    private static IPNetwork ParseNetwork(string token)
    {
        if (!IPNetwork.TryParse(token, out var network))
        {
            throw new InvalidOperationException(
                $"Configuración inválida en '{KnownIPNetworksKey}': '{token}' no es un rango CIDR válido.");
        }

        if (network.PrefixLength <= 0)
        {
            throw new InvalidOperationException(
                $"Configuración inválida en '{KnownIPNetworksKey}': '{token}' no puede usar prefijo /0.");
        }

        return network;
    }
}
