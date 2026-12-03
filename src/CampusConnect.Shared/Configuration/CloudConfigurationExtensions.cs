using Azure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace CampusConnect.Shared.Configuration;

/// <summary>
/// Wires Azure Key Vault (via Managed Identity / DefaultAzureCredential) and Azure App Configuration
/// with Feature Management when configured in cloud environments, while falling back cleanly locally.
/// </summary>
public static class CloudConfigurationExtensions
{
    public static WebApplicationBuilder AddCampusConnectCloudConfiguration(this WebApplicationBuilder builder)
    {
        var keyVaultUri = builder.Configuration["Azure:KeyVaultUri"];
        if (!string.IsNullOrWhiteSpace(keyVaultUri) && Uri.TryCreate(keyVaultUri, UriKind.Absolute, out var kvUri))
        {
            builder.Configuration.AddAzureKeyVault(kvUri, new DefaultAzureCredential());
        }

        var appConfigConnection = builder.Configuration["Azure:AppConfigurationConnectionString"]
            ?? builder.Configuration.GetConnectionString("AppConfig");
        var appConfigEndpoint = builder.Configuration["Azure:AppConfigurationEndpoint"];

        if (!string.IsNullOrWhiteSpace(appConfigConnection))
        {
            builder.Configuration.AddAzureAppConfiguration(options =>
            {
                options.Connect(appConfigConnection)
                    .Select("CampusConnect:*")
                    .UseFeatureFlags(ff => ff.SetRefreshInterval(TimeSpan.FromSeconds(30)));
            });
            builder.Services.AddAzureAppConfiguration();
        }
        else if (!string.IsNullOrWhiteSpace(appConfigEndpoint) && Uri.TryCreate(appConfigEndpoint, UriKind.Absolute, out var acUri))
        {
            builder.Configuration.AddAzureAppConfiguration(options =>
            {
                options.Connect(acUri, new DefaultAzureCredential())
                    .Select("CampusConnect:*")
                    .UseFeatureFlags(ff => ff.SetRefreshInterval(TimeSpan.FromSeconds(30)));
            });
            builder.Services.AddAzureAppConfiguration();
        }

        builder.Services.AddFeatureManagement();
        return builder;
    }
}
