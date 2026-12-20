package com.example.markerplugin

import com.google.auto.service.AutoService
import org.jetbrains.kotlin.compiler.plugin.AbstractCliOption
import org.jetbrains.kotlin.compiler.plugin.CliOption
import org.jetbrains.kotlin.compiler.plugin.CommandLineProcessor
import org.jetbrains.kotlin.compiler.plugin.CompilerPluginRegistrar
import org.jetbrains.kotlin.compiler.plugin.ExperimentalCompilerApi
import org.jetbrains.kotlin.config.CompilerConfiguration
import org.jetbrains.kotlin.config.CompilerConfigurationKey
import org.jetbrains.kotlin.fir.extensions.FirExtensionRegistrarAdapter
import org.jetbrains.kotlin.backend.common.extensions.IrGenerationExtension

internal const val MARKER_PLUGIN_ID = "com.example.markerplugin"
internal val KEY_ENABLED = CompilerConfigurationKey<Boolean>("marker.enabled")

@OptIn(ExperimentalCompilerApi::class)
@AutoService(CommandLineProcessor::class)
internal class MarkerCommandLineProcessor : CommandLineProcessor {
    override val pluginId: String = MARKER_PLUGIN_ID

    override val pluginOptions: Collection<AbstractCliOption> = listOf(
        CliOption(
            optionName = "enabled",
            valueDescription = "<true|false>",
            description = "Enable the marker K2 compiler plugin.",
            required = false,
        ),
    )

    override fun processOption(
        option: AbstractCliOption,
        value: String,
        configuration: CompilerConfiguration,
    ) {
        if (option.optionName == "enabled") {
            configuration.put(KEY_ENABLED, value.toBooleanStrict())
        }
    }
}

@OptIn(ExperimentalCompilerApi::class)
@AutoService(CompilerPluginRegistrar::class)
internal class MarkerPluginRegistrar : CompilerPluginRegistrar() {
    override val supportsK2: Boolean = true

    override fun ExtensionStorage.registerExtensions(configuration: CompilerConfiguration) {
        if (configuration.get(KEY_ENABLED, true)) {
            FirExtensionRegistrarAdapter.registerExtension(MarkerFirRegistrar())
            IrGenerationExtension.registerExtension(MarkerIrExtension())
        }
    }
}
