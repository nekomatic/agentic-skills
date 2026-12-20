// MIT License - Original .NET 10 Aspire AppHost skeleton
// Requires Aspire.Hosting.AppHost SDK in a dedicated AppHost project.
namespace Contoso.Messaging.AppHost;

internal static class AppHostProgram
{
    public static void Main(string[] args)
    {
        var builder = DistributedApplication.CreateBuilder(args);

        var postgresPassword = builder.AddParameter("postgres-password", secret: true);
        var postgres = builder.AddPostgres("postgres", password: postgresPassword)
            .WithDataVolume("contoso-pg-data")
            .AddDatabase("orders-db");

        var broker = builder.AddRabbitMQ("messaging")
            .WithManagementPlugin();

        builder.AddProject<Projects.OrderWorker>("order-worker")
            .WithReference(postgres)
            .WithReference(broker)
            .WaitFor(postgres)
            .WaitFor(broker);

        builder.Build().Run();
    }
}
