using System.Runtime.CompilerServices;

namespace GameLibrary.IntegrationTests;

internal static class NeonAuthTestEnvironment
{
    internal const string BaseUrl = "https://auth.example.invalid/neondb/auth";

    // The API refuses to start without this setting. No test contacts the host.
    [ModuleInitializer]
    internal static void Configure() => Environment.SetEnvironmentVariable("Authentication__NeonAuthBaseUrl", BaseUrl);
}
