"""Minimal Pydantic v2 strict DTO, module-level TypeAdapter, and SecretStr skeleton."""
from __future__ import annotations

import secrets
from typing import Annotated, Literal

from pydantic import AllowInfNan, BaseModel, ConfigDict, Field, SecretStr, TypeAdapter

__all__ = [
    "EVENT_ADAPTER",
    "EventUnion",
    "FiniteFloat",
    "PingEvent",
    "StrictDto",
    "TokenEvent",
    "parse_event",
    "verify_token",
]

FiniteFloat = Annotated[float, AllowInfNan(False)]


class StrictDto(BaseModel):
    model_config = ConfigDict(
        frozen=True,
        extra="forbid",
        strict=True,
        hide_input_in_errors=True,
    )


class TokenEvent(StrictDto):
    kind: Literal["token"]
    api_key: SecretStr
    score: FiniteFloat
    scopes: tuple[str, ...] = ()


class PingEvent(StrictDto):
    kind: Literal["ping"]
    seq: int = Field(ge=0)


EventUnion = Annotated[TokenEvent | PingEvent, Field(discriminator="kind")]
EVENT_ADAPTER: TypeAdapter[EventUnion] = TypeAdapter(EventUnion)


def parse_event(raw_utf8: bytes) -> EventUnion:
    """Validate raw UTF-8 JSON directly inside Rust pydantic-core."""
    return EVENT_ADAPTER.validate_json(raw_utf8)


def verify_token(provided: SecretStr, expected: SecretStr) -> bool:
    """Compare secret values in constant time."""
    return secrets.compare_digest(
        provided.get_secret_value(),
        expected.get_secret_value(),
    )
