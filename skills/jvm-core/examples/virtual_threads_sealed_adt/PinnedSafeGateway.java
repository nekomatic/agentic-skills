package com.example.ledger;

import java.util.concurrent.locks.ReentrantLock;

final class PinnedSafeGateway {
    private static final ScopedValue<String> CORRELATION_ID = ScopedValue.newInstance();
    private final ReentrantLock gate = new ReentrantLock();

    String executeWithLock(String correlationId, java.util.function.Supplier<String> blockingCall) {
        return ScopedValue.where(CORRELATION_ID, correlationId).call(() -> {
            gate.lock();
            try {
                String activeId = CORRELATION_ID.isBound() ? CORRELATION_ID.get() : "none";
                return activeId + ":" + blockingCall.get();
            } finally {
                gate.unlock();
            }
        });
    }
}
