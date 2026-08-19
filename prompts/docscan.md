# 🎯 Docscan and Fix Plan for Xpleria.LightFrame (src/)

Technical brief: This plan will scan all C# files under the repository's src/ directory, analyze XML doc comments, detect inconsistencies between code and documentation, detect references to non-existent symbols, and identify variable/member names that are likely incorrect or unclear. Per the user's choices, the tool will apply conservative fixes automatically (only clear mistakes) but will not create a commit. The analysis and fixes will prioritize all members (public/internal/private).

### Risks / notes:

- I do not have a repository file list API; the plan will enumerate files under src/ using filesystem operations available in the execution environment (Visual Studio workspace). If permissions or tooling prevent that, the process will fall back to scanning files the user indicates.
- Renames will be conservative: only clear typos (e.g., "dependancy" → "dependency"), obvious mismatches between doc param names and method parameter names, syntactically invalid constructs in docs, or incorrect cref references (that can be resolved within the scanned files).
- Changes will be made in-place but not committed. A summary report of all changes and remaining issues will be produced.
- I will not change public API semantics (method signatures) except for renaming local variables or private members where safe; public-facing renames will be flagged for review instead of changed.

### Outputs:

A list of all scanned files.
For each file: issues found (missing/incorrect docs, outdated cref references, doc text mismatches, naming issues), and the applied fix (if any) with a before/after diff snippet.
A summary of pending/ambiguous issues that require manual review.

## 📝 Plan Steps
✅ Enumerate files — Recursively find all .cs files under the repository src/ directory (D:\Desk\Workspace\CS\Libs\Xpleria.LightFrame\src).
✅ Read files — Open each .cs file and parse content for analysis.
✅ Analyze XML docs — For each member (types, methods, properties, fields, constructors):
✅ Detect naming issues — Heuristics to find likely wrong names:
✅ Apply conservative fixes (in-place, no commit):
🔄 Create a detailed report — For each file changed, include a before/after diff and a short rationale. Also include a list of issues found but not modified (ambiguous or public API renames).

Present the report to the user and ask whether to commit changes or make further edits.