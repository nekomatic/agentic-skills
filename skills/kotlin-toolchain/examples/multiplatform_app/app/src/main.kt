package com.example.app

private const val BUILD_STAMP_RESOURCE = "/META-INF/version-stamp/stamp.txt"

fun main() {
    val stamp = object {}.javaClass.getResourceAsStream(BUILD_STAMP_RESOURCE)
        ?.bufferedReader()
        ?.use { it.readText().trim() }
        ?: "unavailable"
    println("app stamp: $stamp")
}
