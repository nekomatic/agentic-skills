package com.example.collections

import kotlinx.collections.immutable.PersistentList
import kotlinx.collections.immutable.persistentListOf

internal data class CartSnapshot(
    val items: PersistentList<String> = persistentListOf(),
) {
    fun withItem(item: String): CartSnapshot =
        copy(items = items.adding(item))

    fun withoutIndex(index: Int): CartSnapshot =
        copy(items = items.removingAt(index))

    fun replacing(index: Int, item: String): CartSnapshot =
        copy(items = items.replacingAt(index, item))

    fun empty(): CartSnapshot =
        copy(items = items.cleared())
}

internal class DelegatingPersistentList<E>(
    private val delegate: PersistentList<E>,
) : PersistentList<E> by delegate {
    override fun adding(element: E): PersistentList<E> =
        DelegatingPersistentList(delegate.adding(element))

    @Suppress("OVERRIDE_DEPRECATION")
    override fun add(element: E): PersistentList<E> = adding(element)
}
