# Memory Discipline & Step 8 Lessons-Learned Capture

## Continuous Memory Cadence

| Step | Action | Rule |
| ---: | --- | --- |
| Step 1 (`Recall`) | Search prior workspace memories before acting | Never skip; check known pitfalls and prior decisions first |
| Step 5 (`Record`) | Persist approved decisions immediately | Record at the moment of decision -- never defer to session end |
| Step 8 (`Correct`) | Update completed state and reusable lessons | Supersede outdated entries instead of adding conflicting duplicates |

Tag every persisted workspace memory with `workspace:{folder-name}`, keep
entries factual and structured, and exclude secrets or personal credentials.

## When to Capture a Lesson (Step 8)

Write a lesson entry whenever any of the following occurs:

- An unexpected failure or subtle edge case was diagnosed and resolved.
- A workflow produced suboptimal output requiring rework.
- A reusable pitfall or compatibility quirk was discovered.
- A checklist or automation tweak saved significant effort.

## Lessons-Learned Template

```markdown
# Lesson: {Short Title}
Date: YYYY-MM-DD
Task: {task or workflow name}
Severity: low | medium | high

## What Happened
{Brief description of the issue or discovery}

## Root Cause
{Underlying cause rather than symptoms}

## Resolution
{Exact fix or process adjustment applied}

## Prevention
{Concrete rule, check, or automation preventing recurrence}
```

## Storage & Index Maintenance

- Save lessons under `{lessons-dir}/YYYY-MM-DD-{task-slug}.md`.
- Register every new lesson with a one-line summary in `{lessons-dir}/README.md`.
- Check `{lessons-dir}/README.md` during Step 1 (`Recall`) before authoring
  new workflows or skills in the same domain.
