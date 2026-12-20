// Minimal original C# (.NET 8-10) skeleton: validated runtime DI root with
// deterministic async LIFO scope teardown.

using Microsoft.Extensions.DependencyInjection;

internal static class CompositionRoot
{
    internal static ServiceProvider BuildValidated(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        configure(services);
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    internal static async Task RunInScopeAsync(
        ServiceProvider root,
        Func<IServiceProvider, Task> work)
    {
        await using var scope = root.CreateAsyncScope();
        await work(scope.ServiceProvider).ConfigureAwait(false);
    }
}
