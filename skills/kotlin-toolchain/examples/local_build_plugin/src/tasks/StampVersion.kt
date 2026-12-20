package com.example.stamp.tasks

import com.example.stamp.Settings
import org.jetbrains.amper.plugins.ExecutionAvoidance
import org.jetbrains.amper.plugins.Output
import org.jetbrains.amper.plugins.TaskAction
import java.nio.file.Files
import java.nio.file.Path

@TaskAction(executionAvoidance = ExecutionAvoidance.Disabled)
fun stampVersion(
    @Output outputDir: Path,
    settings: Settings,
) {
    val override = System.getenv("VERSION_STAMP_OVERRIDE")?.takeIf { it.isNotBlank() }
    val value = override ?: "${settings.channel}-local"
    val target = outputDir.resolve("META-INF/version-stamp/stamp.txt")
    Files.createDirectories(target.parent)
    Files.writeString(target, value)
    println("Wrote version stamp: $value")
}
