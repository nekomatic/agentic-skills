package com.example.settings

import com.intellij.openapi.options.BoundConfigurable
import com.intellij.openapi.ui.DialogPanel
import com.intellij.ui.dsl.builder.AlignX
import com.intellij.ui.dsl.builder.bind
import com.intellij.ui.dsl.builder.bindIntText
import com.intellij.ui.dsl.builder.bindSelected
import com.intellij.ui.dsl.builder.bindText
import com.intellij.ui.dsl.builder.panel

internal enum class TransportMode(val label: String) {
    TLS("TLS 1.3"),
    MTLS("Mutual TLS"),
}

internal data class ServerSettingsState(
    var host: String = "localhost",
    var port: Int = 8443,
    var enabled: Boolean = true,
    var mode: TransportMode = TransportMode.TLS,
)

internal class ServerSettingsConfigurable(
    private val state: ServerSettingsState,
) : BoundConfigurable("Server Connection") {

    override fun createPanel(): DialogPanel = panel {
        row("Host:") {
            textField()
                .align(AlignX.FILL)
                .bindText(state::host)
                .validationOnApply {
                    if (it.text.isBlank()) error("Host must not be empty") else null
                }
        }
        row("Port:") {
            intTextField(range = 1..65535)
                .bindIntText(state::port)
        }
        row {
            checkBox("Enable connection")
                .bindSelected(state::enabled)
        }
        buttonsGroup("Transport mode:") {
            for (mode in TransportMode.entries) {
                row { radioButton(mode.label, mode) }
            }
        }.bind(state::mode)
    }
}
