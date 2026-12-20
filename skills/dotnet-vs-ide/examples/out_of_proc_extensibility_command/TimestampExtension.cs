using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

namespace Contoso.TimestampExtension
{
    [VisualStudioContribution]
    public sealed class TimestampExtension : Extension
    {
        public override ExtensionConfiguration ExtensionConfiguration => new()
        {
            Metadata = new(
                id: "Contoso.TimestampExtension.4c2e1f90-8b3d-4a12-9e6f-7d5c3b1a0e22",
                version: ExtensionAssemblyVersion,
                publisherName: "Contoso",
                displayName: "Insert UTC Timestamp",
                description: "Inserts an ISO-8601 UTC timestamp out-of-process on .NET 8."),
        };

        protected override void InitializeServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddSingleton<ITimestampFormatter, IsoTimestampFormatter>();
            base.InitializeServices(serviceCollection);
        }
    }

    internal interface ITimestampFormatter
    {
        string FormatNow();
    }

    internal sealed class IsoTimestampFormatter : ITimestampFormatter
    {
        public string FormatNow() => System.DateTimeOffset.UtcNow.ToString("O");
    }
}
