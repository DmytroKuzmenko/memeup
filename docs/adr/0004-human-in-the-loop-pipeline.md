# Offline human-in-the-loop Pipeline; narrow runtime AI

> **Current state:** Free-Answer grading is built; the Tutor is not built yet.

Most AI work happens in an offline Pipeline whose output reaches Learners only after Curator approval in the Review Queue. This keeps cost predictable and lets a human catch wrong humour explanations or broken Tasks, which cheap models do produce. Runtime AI is limited to the Tutor and Free-Answer grading, both rate-limited and cached. Fully automatic publishing and an AI that proposes cultural references by itself were rejected, because models confidently invent sources.
