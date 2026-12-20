# Chain of Hindsight (CoH) Record Template

Structured failure record that makes failed approaches useful for future sessions.

## Purpose

Failed attempts are valuable data. Without structured records, future sessions
repeat the same broken strategies. CoH records ensure that:
- The failure is documented with its root cause.
- The insight gained from the failure is explicit.
- The pivot direction is clear for the next attempt.

## When to Use

- **Mandatory**: For every refuted experiment in a research investigation.
- **Mandatory**: After any Step-Back Protocol execution.
- **Optional**: For inconclusive experiments where useful insights were gained.

## Template: Investigation Context

```markdown
# Experiment: [Approach Name]

## Hypothesis Tested
[Hypothesis identifier and statement]

## Method
[What was done, what tools were used, what data was examined]

## Observations
[Raw results. Separate from interpretation. Evidence-first.]

## Interpretation
[What the observations mean for the hypothesis]

## Outcome
Refuted

## Chain of Hindsight

### Failed Trajectory
[Describe the approach taken and how it failed, including specific errors or dead-end indicators.]

### Root Cause
[Why did this approach fail -- underlying principle violated or false assumption, not symptoms.]

### Step-Back Insight
[General engineering or domain principle learned from this failure.]

### Pivot Direction
[New approach suggested by this failure and any replacement hypothesis.]
```

## Template: Coding Context

```markdown
# Step-Back: [Short Title]
Date: YYYY-MM-DD
Task: [Spec, issue, or task reference]
Trigger: [3-retry / manual / checkpoint]

## Failed Trajectory
[What was attempted and how it failed across attempts]

## Root Cause
[Why the fundamental approach was wrong]

## Step-Back Insight
[First-principles reasoning that revealed the issue]

## Corrected Trajectory
[New approach taken after the step-back]

## Result
[Outcome of the new approach and whether further pivots were required]
```

## Storage Locations

| Context | File Location | Memory Tag Suggestion |
| --- | --- | --- |
| Investigation experiment | `{research-dir}/{topic}/experiments/{exp-slug}.md` | `step-back, research, workspace:{name}` |
| Coding step-back | `{lessons-dir}/YYYY-MM-DD-stepback-{slug}.md` | `step-back, lesson, workspace:{name}` |
