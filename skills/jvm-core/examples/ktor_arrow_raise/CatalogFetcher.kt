package com.example.catalog

import arrow.core.raise.Raise
import arrow.core.raise.either
import arrow.fx.coroutines.parMap
import arrow.fx.coroutines.resourceScope
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.statement.bodyAsChannel
import io.ktor.utils.io.ByteReadChannel
import io.ktor.utils.io.readAvailable

sealed interface CatalogError {
    data class EmptyResponse(val itemId: String) : CatalogError
    data class InvalidPayload(val itemId: String, val reason: String) : CatalogError
}

internal class CatalogFetcher(
    private val httpClient: HttpClient,
    private val maxConcurrency: Int = 4,
) {
    suspend fun fetchBatch(ids: List<String>) = either<CatalogError, List<String>> {
        resourceScope {
            val buffer = ByteArray(4096)
            onRelease { buffer.fill(0) }
            ids.parMap(concurrency = maxConcurrency) { id ->
                fetchOne(id)
            }
        }
    }

    context(Raise<CatalogError>)
    private suspend fun fetchOne(id: String): String {
        val channel: ByteReadChannel = httpClient.get("https://catalog.example.internal/items/$id").bodyAsChannel()
        val chunk = ByteArray(1024)
        val read = channel.readAvailable(chunk, 0, chunk.size)
        if (read <= 0) raise(CatalogError.EmptyResponse(id))
        return chunk.decodeToString(0, read).trim().ifEmpty {
            raise(CatalogError.InvalidPayload(id, "blank payload"))
        }
    }
}
