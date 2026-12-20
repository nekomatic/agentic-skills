package com.example.security;

import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.annotation.Order;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.security.config.Customizer;
import org.springframework.security.config.annotation.method.configuration.EnableMethodSecurity;
import org.springframework.security.config.annotation.web.builders.HttpSecurity;
import org.springframework.security.config.http.SessionCreationPolicy;
import org.springframework.security.web.SecurityFilterChain;
import org.springframework.stereotype.Service;

@Configuration(proxyBeanMethods = false)
@EnableMethodSecurity(order = 100)
class SecurityEdgeConfig {

    @Bean
    @Order(1)
    SecurityFilterChain apiJwtChain(HttpSecurity http) throws Exception {
        return http
            .securityMatcher("/api/**")
            .sessionManagement(sm -> sm.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
            .csrf(csrf -> csrf.disable())
            .oauth2ResourceServer(rs -> rs.jwt(Customizer.withDefaults()))
            .authorizeHttpRequests(auth -> auth.anyRequest().authenticated())
            .build();
    }

    @Bean
    @Order(2)
    SecurityFilterChain bffSessionChain(HttpSecurity http) throws Exception {
        return http
            .securityMatcher("/ui/**")
            .oauth2Login(Customizer.withDefaults())
            .authorizeHttpRequests(auth -> auth.anyRequest().authenticated())
            .build();
    }
}

@Service
class AccountPolicyService {
    @PreAuthorize("hasAuthority('SCOPE_accounts:read')")
    String loadSummary(String accountId) {
        return "summary:" + accountId;
    }
}
