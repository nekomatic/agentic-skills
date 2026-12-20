package com.example.workflows;

import io.temporal.activity.ActivityInterface;
import io.temporal.activity.ActivityMethod;
import io.temporal.activity.ActivityOptions;
import io.temporal.workflow.Workflow;
import io.temporal.workflow.WorkflowInterface;
import io.temporal.workflow.WorkflowMethod;
import java.time.Duration;

@WorkflowInterface
interface InvoiceWorkflow {
    @WorkflowMethod
    String process(String invoiceId);
}

@ActivityInterface
interface InvoiceActivities {
    @ActivityMethod
    boolean charge(String invoiceId, String idempotencyKey);
}

final class InvoiceWorkflowImpl implements InvoiceWorkflow {
    private final InvoiceActivities activities = Workflow.newActivityStub(
        InvoiceActivities.class,
        ActivityOptions.newBuilder()
            .setStartToCloseTimeout(Duration.ofSeconds(30))
            .build()
    );

    @Override
    public String process(String invoiceId) {
        String idempotencyKey = Workflow.randomUUID().toString();
        long startedAt = Workflow.currentTimeMillis();
        int version = Workflow.getVersion("charge-step", Workflow.DEFAULT_VERSION, 1);
        boolean ok = activities.charge(invoiceId, idempotencyKey);
        return (ok ? "PAID:" : "FAILED:") + version + ":" + startedAt;
    }
}
