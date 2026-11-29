namespace Fps.AccountService;

public static class AccountHealthEndpoints
{
    public static void MapAccountHealthEndpoint(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Json(new { status = "ok", service = "fps-account", apiVersion = 2 }));
    }
}
