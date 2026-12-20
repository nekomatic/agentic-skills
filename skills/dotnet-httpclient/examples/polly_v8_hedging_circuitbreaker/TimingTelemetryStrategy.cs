// Licensed under the MIT License.
// Original .NET 8-10 skeleton: custom proactive Polly v8 ResilienceStrategy
// reporting slow executions via TimeProvider without blocking callbacks.
// Note: App-vNext/Polly is BSD-3-Clause; preserve upstream notices in redistributions.

using Polly;

namespace Example.HttpClient.Resilience;

internal sealed class TimingStrategyOptions : ResilienceStrategyOptions
{
    public TimeSpan SlowThreshold { get; init; } = TimeSpan.FromSeconds(2);
    public Action<TimeSpan>? OnSlowExecution { get; init; }
}

internal sealed class TimingTelemetryStrategy(
    TimingStrategyOptions options,
    TimeProvider clock) : ResilienceStrategy
{
    protected override async ValueTask<Outcome<TResult>> ExecuteCore<TResult, TState>(
        Func<ResilienceContext, TState, ValueTask<Outcome<TResult>>> callback,
        ResilienceContext context,
        TState state)
    {
        var start = clock.GetTimestamp();
        var outcome = await callback(context, state).ConfigureAwait(false);
        var elapsed = clock.GetElapsedTime(start);

        if (elapsed >= options.SlowThreshold)
        {
            options.OnSlowExecution?.Invoke(elapsed);
        }

        return outcome;
    }
}
