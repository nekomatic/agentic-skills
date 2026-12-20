package com.example.transport;

import io.netty.buffer.ByteBuf;
import io.netty.channel.ChannelHandlerContext;
import io.netty.channel.ChannelInboundHandlerAdapter;
import io.netty.util.ReferenceCountUtil;
import java.time.Duration;
import okhttp3.ConnectionPool;
import okhttp3.OkHttpClient;
import java.util.concurrent.TimeUnit;

final class SafeInboundByteHandler extends ChannelInboundHandlerAdapter {
    private static final int MAX_FRAME_BYTES = 1024 * 1024;

    @Override
    public void channelRead(ChannelHandlerContext ctx, Object msg) {
        try {
            if (msg instanceof ByteBuf buf) {
                if (buf.readableBytes() > MAX_FRAME_BYTES) {
                    ctx.close();
                    return;
                }
                ctx.fireChannelRead(buf.retain());
            } else {
                ctx.fireChannelRead(msg);
            }
        } finally {
            ReferenceCountUtil.release(msg);
        }
    }
}

final class SharedOkHttpFactory {
    private static final OkHttpClient SHARED = new OkHttpClient.Builder()
        .connectionPool(new ConnectionPool(32, 5, TimeUnit.MINUTES))
        .connectTimeout(Duration.ofSeconds(3))
        .readTimeout(Duration.ofSeconds(5))
        .writeTimeout(Duration.ofSeconds(5))
        .callTimeout(Duration.ofSeconds(10))
        .build();

    private SharedOkHttpFactory() {}

    static OkHttpClient clientWithReadTimeout(Duration readTimeout) {
        return SHARED.newBuilder()
            .readTimeout(readTimeout)
            .build();
    }
}
