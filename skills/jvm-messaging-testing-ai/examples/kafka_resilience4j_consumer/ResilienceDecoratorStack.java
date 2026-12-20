package com.example.messaging;

import io.github.resilience4j.circuitbreaker.CircuitBreaker;
import io.github.resilience4j.circuitbreaker.CircuitBreakerConfig;
import io.github.resilience4j.ratelimiter.RateLimiter;
import io.github.resilience4j.ratelimiter.RateLimiterConfig;
import io.github.resilience4j.retry.Retry;
import io.github.resilience4j.retry.RetryConfig;
import io.github.resilience4j.timelimiter.TimeLimiter;
import io.github.resilience4j.timelimiter.TimeLimiterConfig;
import java.io.IOException;
import java.time.Duration;
import java.util.concurrent.Callable;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutorService;
import java.util.function.Supplier;

final class ResilienceDecoratorStack {
    private ResilienceDecoratorStack() {}

    static <T> Supplier<T> decorate(String name, ExecutorService executor, Supplier<T> action) {
        TimeLimiter timeLimiter = TimeLimiter.of(name, TimeLimiterConfig.custom()
            .timeoutDuration(Duration.ofSeconds(2))
            .build());
        RateLimiter rateLimiter = RateLimiter.of(name, RateLimiterConfig.custom()
            .limitForPeriod(50)
            .limitRefreshPeriod(Duration.ofSeconds(1))
            .timeoutDuration(Duration.ofMillis(100))
            .build());
        CircuitBreaker circuitBreaker = CircuitBreaker.of(name, CircuitBreakerConfig.custom()
            .slidingWindowSize(20)
            .failureRateThreshold(50f)
            .slowCallRateThreshold(50f)
            .slowCallDurationThreshold(Duration.ofSeconds(1))
            .build());
        Retry retry = Retry.of(name, RetryConfig.custom()
            .maxAttempts(3)
            .waitDuration(Duration.ofMillis(150))
            .retryExceptions(IOException.class)
            .build());

        Callable<T> timed = TimeLimiter.decorateFutureSupplier(
            timeLimiter,
            () -> CompletableFuture.supplyAsync(action, executor)
        );
        Callable<T> limited = RateLimiter.decorateCallable(rateLimiter, timed);
        Callable<T> broken = CircuitBreaker.decorateCallable(circuitBreaker, limited);
        Callable<T> retried = Retry.decorateCallable(retry, broken);

        return () -> {
            try {
                return retried.call();
            } catch (RuntimeException ex) {
                throw ex;
            } catch (Exception ex) {
                throw new IllegalStateException("Resilience pipeline failed", ex);
            }
        };
    }
}
