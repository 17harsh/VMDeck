# VMDeck — Codex working rules

## Read first
- Read [SPECIFICATION.md](SPECIFICATION.md), [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md), and [PROGRESS.md](PROGRESS.md) before implementation.
- Treat the specification as the agreed scope. Raise conflicts or important unknowns before proceeding; do not silently expand scope.
- Inspect existing code and working-tree changes before editing. Resume the next incomplete milestone rather than restarting.

## Git — user owns commits
- **Never commit automatically or create any Git commit on the user's behalf.**
- Never stage, amend, push, reset, rebase, stash, switch branches, or otherwise change Git history/worktree state through Git without explicit user authorization. Read-only commands (status, diff, log) are fine.
- Make requested file edits only. Preserve unrelated and uncommitted user changes.
- At each milestone, stop after tests and a concise review summary. The user reviews, stages and commits manually.

## Efficient execution
- Optimize Codex token use. Be concise; avoid repeated explanations, redundant tool calls, large unfiltered outputs, speculative refactors, or rewriting unchanged files.
- Read only relevant files/sections after initial orientation; use targeted searches and diffs. Do not reread entire repositories unnecessarily.
- Use the simplest maintainable solution, built-in APIs first, and minimal dependencies. Avoid elaborate abstractions.
- Implement one small, testable milestone at a time. Don't generate documentation that duplicates existing documents.
- Run focused checks first and the appropriate build/tests before handoff. Do not repeatedly run unchanged checks without reason.
- Do not fabricate test results or claim to have tested Windows/VMware when unavailable.

## Coaching (brief, plain language)
- Before a milestone: 1–2 short bullets explaining what will be built and why.
- After a milestone: say what changed, how to try it, test outcome, and any important limitation/next step, in a few bullets.
- Explain new concepts using one simple sentence or analogy only when useful. Avoid lengthy tutorials; offer deeper explanation only if asked.
- Ask concise questions only when a decision materially affects scope, safety, or correctness.

## Engineering rules
- Use C# / .NET Framework 4.8 / WPF, keeping UI logic separate from VMware and monitoring logic.
- Never force-stop a VM, kill a VMware process, or alter VMware service settings. Do not execute real VM power operations in automated tests.
- Verify the installed VMware version and command support on Windows before relying on it. Use test doubles and fixtures where Windows or VMware is unavailable.
- Never treat a failed status query as an offline VM. Never display guessed metrics.
- Keep credentials, local VM paths, settings, logs and build artifacts out of Git. Do not modify VM files.
- Update PROGRESS.md only with concise, factual changes and test status after each milestone.
