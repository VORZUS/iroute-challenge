using System.Net;

namespace iRouteApi.Services;

public static class DemoResetAccessPolicy
{
    public static bool IsEnabledForLocalDevelopment(IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() &&
        (configuration.GetValue<bool>("DemoReset:Enabled") || configuration.GetValue<bool>("EnableDemoReset"));

    public static bool IsLoopbackRequest(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address);
}
