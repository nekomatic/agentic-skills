package com.example.data;

import com.fasterxml.jackson.annotation.JsonSubTypes;
import com.fasterxml.jackson.annotation.JsonTypeInfo;
import tools.jackson.databind.DeserializationFeature;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.jsontype.BasicPolymorphicTypeValidator;

sealed interface DomainEvent permits DomainEvent.OrderCreated, DomainEvent.OrderCancelled {
    record OrderCreated(String orderId) implements DomainEvent {}
    record OrderCancelled(String orderId, String reason) implements DomainEvent {}
}

final class SafeJsonMapperFactory {
    private SafeJsonMapperFactory() {}

    static JsonMapper createStrictMapper() {
        BasicPolymorphicTypeValidator validator = BasicPolymorphicTypeValidator.builder()
            .allowIfSubType(DomainEvent.OrderCreated.class)
            .allowIfSubType(DomainEvent.OrderCancelled.class)
            .build();
        return JsonMapper.builder()
            .polymorphicTypeValidator(validator)
            .enable(DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES)
            .build();
    }
}
