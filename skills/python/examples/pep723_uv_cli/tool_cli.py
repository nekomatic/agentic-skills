# /// script
# requires-python = ">=3.12"
# dependencies = []
# ///
"""Minimal PEP 723 CLI skeleton demonstrating uv, dataclasses, Decimal, and safe subprocess."""
from __future__ import annotations

import argparse
from dataclasses import dataclass
from decimal import Decimal
import math
import subprocess
from typing import Final

__all__ = ["PriceConfig", "calculate_total", "slice_header", "totals_match"]

MIN_UNIT_PRICE: Final[Decimal] = Decimal("0.01")
DEFAULT_TAX_RATE: Final[Decimal] = Decimal("0.08")
HEADER_BYTES: Final[int] = 4


@dataclass(frozen=True, slots=True)
class PriceConfig:
    unit_price: Decimal
    quantity: int
    tax_rate: Decimal = DEFAULT_TAX_RATE
    tags: tuple[str, ...] = ()


def calculate_total(cfg: PriceConfig) -> Decimal:
    if cfg.unit_price < MIN_UNIT_PRICE:
        raise ValueError("unit_price must be at least 0.01")
    if cfg.quantity < 0:
        raise ValueError("quantity cannot be negative")
    subtotal = cfg.unit_price * cfg.quantity
    return (subtotal * (Decimal("1.00") + cfg.tax_rate)).quantize(MIN_UNIT_PRICE)


def totals_match(observed: float, expected: float) -> bool:
    return math.isclose(observed, expected, rel_tol=1e-9, abs_tol=1e-12)


def slice_header(frame: bytes) -> memoryview:
    with memoryview(frame) as view:
        return view[:HEADER_BYTES]


def _read_git_version() -> str:
    result = subprocess.run(
        ["git", "--version"],
        shell=False,
        check=True,
        capture_output=True,
        text=True,
    )
    return result.stdout.strip()


def _parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Compute quantized decimal total.")
    parser.add_argument("--price", type=str, default="19.95")
    parser.add_argument("--qty", type=int, default=2)
    parser.add_argument("--check-git", action="store_true")
    return parser.parse_args()


def main() -> int:
    args = _parse_args()
    cfg = PriceConfig(unit_price=Decimal(args.price), quantity=args.qty)
    total = calculate_total(cfg)
    print(f"total={total}")
    if args.check_git:
        print(_read_git_version())
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
