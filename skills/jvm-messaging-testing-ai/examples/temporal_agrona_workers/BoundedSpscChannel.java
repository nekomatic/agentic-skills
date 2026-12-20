package com.example.lowlatency;

import java.nio.ByteBuffer;
import org.agrona.concurrent.MessageHandler;
import org.agrona.concurrent.UnsafeBuffer;
import org.agrona.concurrent.ringbuffer.OneToOneRingBuffer;
import org.agrona.concurrent.ringbuffer.RingBufferDescriptor;

final class BoundedSpscChannel {
    private static final int PAYLOAD_MSG_TYPE = 1;
    private final OneToOneRingBuffer ringBuffer;

    BoundedSpscChannel(int dataCapacityPowerOfTwo) {
        int totalBytes = dataCapacityPowerOfTwo + RingBufferDescriptor.TRAILER_LENGTH;
        this.ringBuffer = new OneToOneRingBuffer(new UnsafeBuffer(ByteBuffer.allocateDirect(totalBytes)));
    }

    boolean tryPublish(byte[] message) {
        int claimIndex = ringBuffer.tryClaim(PAYLOAD_MSG_TYPE, message.length);
        if (claimIndex < 0) {
            return false;
        }
        ringBuffer.buffer().putBytes(claimIndex, message);
        ringBuffer.commit(claimIndex);
        return true;
    }

    int drainBounded(int maxMessages, MessageHandler handler) {
        return ringBuffer.read(handler, maxMessages);
    }
}
