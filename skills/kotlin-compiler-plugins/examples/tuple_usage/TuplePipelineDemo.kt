package com.example.tupledemo

import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

internal data class UserSummary(val id: String, val name: String)
internal data class QuotaInfo(val remaining: Int)

internal suspend fun loadDashboard(
    loadUser: suspend () -> UserSummary,
    loadQuota: suspend () -> QuotaInfo,
): Pair<UserSummary, QuotaInfo> = coroutineScope {
    // With generated Tuple utilities from scripts/generate.py, replace Pair/Triple with:
    // awaitAll({ loadUser() }, { loadQuota() }) or awaitAllCatching(...) for isolated Result failures.
    val user = async { loadUser() }
    val quota = async { loadQuota() }
    user.await() to quota.await()
}
