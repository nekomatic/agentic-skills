# Step-Back: Parsing Escaped Nested Config Strings

Date: 2026-03-14
Task: Issue #142 -- parse inline key=value config headers
Trigger: 3-retry (same regex-based approach failed three times)

## Failed Trajectory
1. Attempt 1: Used `r"(\w+)=([^,]+)"` -- broke on quoted values containing commas.
2. Attempt 2: Added quote branch `r'(\w+)=(?:"([^"]*)"|([^,]+))'` -- broke on escaped quotes `\"`.
3. Attempt 3: Added negative lookbehind -- broke on trailing escaped backslash `\\"` and nested quotes.

## Abstract Question (Step 1)
What formal parsing mechanism accurately handles context-free delimiters,
quoting, and escape sequences in linear time?

## Root Cause (Steps 2--3)
Regular expressions lack reliable state tracking for nested escape sequences
and quote parity. Existing project parser tests require exact round-tripping
for `\"` and `\\` inside quoted strings.

## Step-Back Insight
When input contains paired delimiters with escape characters, a small
explicit character-by-character state machine (or standard library parser) is
simpler, linear-time, and immune to catastrophic backtracking.

## Corrected Trajectory (Step 4)
Replaced regex extraction with a 35-line explicit state machine (`OUTSIDE`,
`IN_KEY`, `IN_VALUE`, `IN_QUOTED`, `ESCAPE`) returning explicit parse errors
with byte offsets on unclosed quotes.

## Result
- Unit suite: `18/18` passed including fuzz cases for `\"`, `\\`, and empty values.
- Regex dependency removed; zero further pivots required.
