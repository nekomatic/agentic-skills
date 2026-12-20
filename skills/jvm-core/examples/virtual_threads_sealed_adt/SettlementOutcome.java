package com.example.ledger;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.List;
import java.util.Objects;

sealed interface SettlementOutcome permits SettlementOutcome.Settled, SettlementOutcome.Rejected {

    record Settled(String settlementId, BigDecimal amount, List<String> auditTags)
        implements SettlementOutcome {
        Settled {
            Objects.requireNonNull(settlementId, "settlementId");
            Objects.requireNonNull(amount, "amount");
            auditTags = List.copyOf(Objects.requireNonNull(auditTags, "auditTags"));
        }

        boolean matchesExactAmount(BigDecimal expected) {
            return amount.compareTo(expected) == 0;
        }
    }

    record Rejected(String code, String reason) implements SettlementOutcome {
        Rejected {
            Objects.requireNonNull(code, "code");
            Objects.requireNonNull(reason, "reason");
        }
    }

    static BigDecimal parseCurrency(String raw) {
        return new BigDecimal(raw).setScale(2, RoundingMode.HALF_EVEN);
    }

    static String summarize(SettlementOutcome outcome) {
        return switch (outcome) {
            case Settled s -> "settled:" + s.settlementId() + ":" + s.amount().toPlainString();
            case Rejected r -> "rejected:" + r.code();
        };
    }
}
