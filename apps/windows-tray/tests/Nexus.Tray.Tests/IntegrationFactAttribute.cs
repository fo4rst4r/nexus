using Xunit;

namespace Nexus.Tray.Tests;

/// <summary>Runs only against a real, throwaway Nexus API: NEXUS_IT_URL (loopback), NEXUS_IT_USER, NEXUS_IT_PASSWORD. Never production.</summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("NEXUS_IT_URL") is null) Skip = "Set NEXUS_IT_URL to a throwaway Nexus API to run.";
    }
}
