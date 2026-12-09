# 4.0.0 — consolidated project

Combined the previous tester, offline analyzer and session-only exporter under one entry point with Windows setup and menu launchers. Kept compatibility entry points for familiar script names.

Default system prompt is extracted exactly from the supplied v3 tester. Original user-supplied wording is also provided in a separate readable prompt file, with the distinction documented. CSV userPrompt history is not rephrased or truncated by the project.

Added durable per-attempt journal/CSV writes, frozen prompt selection with full text, request/prompt hashes, response archives, actual returned model IDs, token usage and software/version metadata, plus resume support and a concurrent-run lock. Historical v3 runs can be analyzed/exported but cannot be resumed as fully specified v4 runs.

Corrected tied majorities from the previous Audio-favoring rule to explicit Tie; made pairwise agreement undefined with fewer than two valid repeats and entropy undefined with none. Separated valid-run denominators, missing labels, failures, not-attempted repetitions, macro averages and pooled rates. Kept compatibility aliases for prior metric names.

Exporter extracts only s2/s3 from participant-prefixed filenames, works with Windows or Unix source path separators, preflights collisions, preserves Unicode/newlines, and never allows two CSV records to overwrite each other. Sequential-within-folder indexing remains an explicit option and retains provenance in a manifest.

No new API outputs were generated when assembling or testing this archive. This version does not retroactively change or relabel the supplied raw decisions.
