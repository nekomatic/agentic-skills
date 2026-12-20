package com.example.data;

import java.time.Instant;
import java.util.List;
import java.util.UUID;
import org.springframework.data.domain.ScrollPosition;
import org.springframework.data.domain.Window;
import org.springframework.data.jpa.repository.EntityGraph;
import org.springframework.data.repository.Repository;

record OrderSummaryView(UUID id, String status, Instant createdAt) {}

interface OrderQueryRepository extends Repository<OrderEntity, UUID> {
    @EntityGraph(attributePaths = {"lineItems"}, type = EntityGraph.EntityGraphType.FETCH)
    Window<OrderSummaryView> findTop50ByStatusOrderByCreatedAtDescIdDesc(
        String status,
        ScrollPosition position
    );
}

final class OrderEntity {}
