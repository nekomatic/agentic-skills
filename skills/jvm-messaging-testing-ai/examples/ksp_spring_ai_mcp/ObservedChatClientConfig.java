package com.example.ai;

import io.micrometer.observation.ObservationRegistry;
import org.springframework.ai.chat.client.ChatClient;
import org.springframework.ai.chat.client.advisor.SimpleLoggerAdvisor;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

@Configuration(proxyBeanMethods = false)
class ObservedChatClientConfig {

    @Bean
    ChatClient observedChatClient(
        ChatClient.Builder builder,
        ObservationRegistry observationRegistry
    ) {
        return builder
            .defaultSystem("Answer concisely using only verified tool outputs.")
            .defaultAdvisors(new SimpleLoggerAdvisor())
            .build();
    }
}
