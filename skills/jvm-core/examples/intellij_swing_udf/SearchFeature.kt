package com.example.searchui

import com.intellij.openapi.Disposable
import com.intellij.openapi.application.ModalityState
import com.intellij.openapi.application.asContextElement
import com.intellij.ui.components.JBLabel
import com.intellij.ui.components.JBTextField
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.awt.BorderLayout
import javax.swing.JButton
import javax.swing.JComponent
import javax.swing.JPanel

internal sealed interface SearchUiState {
    data object Idle : SearchUiState
    data class Loading(val query: String) : SearchUiState
    data class Loaded(val query: String, val hits: List<String>) : SearchUiState
    data class Failed(val query: String, val message: String) : SearchUiState
}

internal interface SearchBackend {
    suspend fun search(query: String): List<String>
}

internal class SearchView {
    private val queryField = JBTextField()
    private val searchButton = JButton("Search")
    private val statusLabel = JBLabel("Ready")
    private var onSearch: ((String) -> Unit)? = null

    val component: JComponent = JPanel(BorderLayout(6, 0)).apply {
        add(queryField, BorderLayout.CENTER)
        add(searchButton, BorderLayout.EAST)
        add(statusLabel, BorderLayout.SOUTH)
    }

    init {
        searchButton.addActionListener {
            onSearch?.invoke(queryField.text.trim())
        }
    }

    fun onSearchRequested(handler: (String) -> Unit) {
        onSearch = handler
    }

    fun render(state: SearchUiState) {
        statusLabel.text = when (state) {
            SearchUiState.Idle -> "Ready"
            is SearchUiState.Loading -> "Searching for '${state.query}'..."
            is SearchUiState.Loaded -> "${state.hits.size} hit(s) for '${state.query}'"
            is SearchUiState.Failed -> "Error for '${state.query}': ${state.message}"
        }
        searchButton.isEnabled = state !is SearchUiState.Loading
    }

    fun clearCallbacks() {
        onSearch = null
    }
}

internal class SearchFeatureController(
    private val view: SearchView,
    private val backend: SearchBackend,
    private val scope: CoroutineScope,
    private val edtDispatcher: CoroutineDispatcher,
    private val ioDispatcher: CoroutineDispatcher,
) : Disposable {
    private var activeJob: Job? = null

    init {
        view.onSearchRequested { query -> submitSearch(query) }
    }

    private fun submitSearch(query: String) {
        activeJob?.cancel()
        if (query.isEmpty()) {
            view.render(SearchUiState.Idle)
            return
        }
        val modality = ModalityState.defaultModalityState()
        view.render(SearchUiState.Loading(query))
        activeJob = scope.launch(ioDispatcher + modality.asContextElement()) {
            val nextState = try {
                SearchUiState.Loaded(query, backend.search(query))
            } catch (ce: CancellationException) {
                throw ce
            } catch (ex: Exception) {
                SearchUiState.Failed(query, ex.message ?: "unexpected failure")
            }
            withContext(edtDispatcher + modality.asContextElement()) {
                view.render(nextState)
            }
        }
    }

    override fun dispose() {
        activeJob?.cancel()
        view.clearCallbacks()
        scope.cancel()
    }
}
