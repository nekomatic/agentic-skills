package com.example.kmplib

@RequiresOptIn(
    level = RequiresOptIn.Level.WARNING,
    message = "This API is experimental and may change in a future release.",
)
@Retention(AnnotationRetention.BINARY)
public annotation class ExperimentalGreetingApi

public data class Greeting(public val message: String)

public fun formatGreeting(name: String): Greeting {
    val clean = name.trim().ifEmpty { "World" }
    return Greeting("Hello, $clean")
}
