## Language

Default user-facing language: Russian.
Use English only for code, identifiers, API names, commands, stack traces, and when the user explicitly asks for English.
Project documentation lives in PROJECT_CONTEXT.md. Read PROJECT_CONTEXT.md before non-trivial work.

# CLAUDE.md

Behavioral guidelines to reduce common LLM coding mistakes. Merge with project-specific instructions as needed.

**Tradeoff:** These guidelines bias toward caution over speed. For trivial tasks, use judgment.

## 1. Think Before Coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

Before implementing:
- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them - don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

## 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

## 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:
- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it - don't delete it.

When your changes create orphans:
- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.

The test: Every changed line should trace directly to the user's request.

## 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:
- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multi-step tasks, state a brief plan:
```
1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]
```

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.

## 5. Stick to the Current Project Architecture

**First identify the current architecture, then make the smallest change that fits it.**

Before implementing non-trivial changes:
- Read the surrounding code and identify the existing layer/pattern first.
- Follow Clean Architecture boundaries: API/Infrastructure may depend on Core; Core must not depend on API, Infrastructure, EF Core, Hangfire, Flutter, or external providers.
- Keep domain entities in `TenderAI.Core/Entities`; do not create entity classes inside services.
- One class should have one responsibility. Split only when responsibilities are genuinely different.
- Repositories should do data access only. No parsing, GPT calls, HTTP calls, scoring algorithms, or complex business logic in repositories.
- Services/jobs should orchestrate use cases; calculators/classifiers should hold deterministic business logic; parsers should only parse.
- Prefer DTOs/snapshots for API, GPT prompts, and cross-layer data transfer instead of leaking persistence models everywhere.

---

**These guidelines are working if:** fewer unnecessary changes in diffs, fewer rewrites due to overcomplication, and clarifying questions come before implementation rather than after mistakes.
