using BenchmarkDotNet.Running;

internal static class Program
{
    // Run strictly in Release mode:
    // dotnet run -c Release -- --filter "*TelemetryFormatting*" --exporters json
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
