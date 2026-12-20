package com.example.stamp

import org.jetbrains.amper.plugins.Configurable

@Configurable
interface Settings {
    val channel: String get() = "dev"
}
