package com.example.transport;

import io.grpc.CallCredentials;
import io.grpc.Grpc;
import io.grpc.ManagedChannel;
import io.grpc.Metadata;
import io.grpc.TlsChannelCredentials;
import java.io.File;
import java.io.IOException;
import java.util.concurrent.Executor;
import java.util.concurrent.TimeUnit;

final class GrpcChannelFactory {
    private static final Metadata.Key<String> AUTHORIZATION =
        Metadata.Key.of("authorization", Metadata.ASCII_STRING_MARSHALLER);

    private GrpcChannelFactory() {}

    static ManagedChannel createMtlsChannel(String host, int port, File trustCerts) throws IOException {
        TlsChannelCredentials creds = (TlsChannelCredentials) TlsChannelCredentials.newBuilder()
            .trustManager(trustCerts)
            .build();
        return Grpc.newChannelBuilderForAddress(host, port, creds).build();
    }

    static CallCredentials bearerCredentials(String token) {
        return new CallCredentials() {
            @Override
            public void applyRequestMetadata(RequestInfo info, Executor executor, MetadataApplier applier) {
                executor.execute(() -> {
                    Metadata headers = new Metadata();
                    headers.put(AUTHORIZATION, "Bearer " + token);
                    applier.apply(headers);
                });
            }
        };
    }

    static long defaultDeadlineMillis() {
        return TimeUnit.SECONDS.toMillis(3);
    }
}
