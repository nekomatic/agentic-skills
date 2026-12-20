package com.example.catalog

import io.ktor.server.application.createApplicationPlugin
import io.ktor.server.application.call
import io.ktor.server.request.receiveNullable
import io.ktor.server.response.respond
import io.ktor.http.HttpStatusCode
import io.ktor.server.routing.post
import io.ktor.server.routing.Routing
import io.ktor.util.AttributeKey

internal val RequestTraceKey = AttributeKey<String>("RequestTraceId")

internal val TraceHeaderPlugin = createApplicationPlugin(name = "TraceHeaderPlugin") {
    onCall { call ->
        val header = call.request.headers["X-Trace-Id"] ?: "missing"
        call.attributes.put(RequestTraceKey, header)
    }
}

internal data class LookupRequest(val itemIds: List<String>)

internal fun Routing.installCatalogRoutes(fetcher: CatalogFetcher) {
    post("/catalog/batch") {
        val req = call.receiveNullable<LookupRequest>()
        if (req == null || req.itemIds.isEmpty()) {
            call.respond(HttpStatusCode.BadRequest, "missing itemIds")
            return@post
        }
        fetcher.fetchBatch(req.itemIds).fold(
            ifLeft = { call.respond(HttpStatusCode.UnprocessableEntity, it.toString()) },
            ifRight = { call.respond(HttpStatusCode.OK, it) },
        )
    }
}
