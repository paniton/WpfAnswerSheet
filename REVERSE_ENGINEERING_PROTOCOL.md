# Reverse Engineering & Code Verification Protocol

## 1. Project Context & Attribution
- `WpfAnswerSheet` is an open-source project released under the **Apache License 2.0**.
- **Author**: **Panit Onpokaew**.
- **Co-Assistant**: **Gemini**.
- Code inspection, test construction, and documentation updates follow grounded verification standards for both the author and co-assistant workflow.

## 2. Inspect Real Code Before Editing or Testing
- Always verify actual class names, constructors, properties, commands, and event notifications in the codebase before modifying UI bindings, ViewModels, or unit tests.
- Never guess or invent unverified API members in production code; check existing types and property names directly in the solution.

## 3. Safe Reflection & Test Fixture Construction
- When a test helper must construct or inspect types across assemblies or ViewModel collections without hardcoding unconfirmed constructors, resolve `Type`, `PropertyInfo`, and `ConstructorInfo` explicitly and supply safe non-null defaults for parameters (`int`, `string`, collections, value types).
- Unwrap `TargetInvocationException.InnerException` in test helpers when invoking constructors or members so real underlying exceptions are surfaced clearly.
- Always follow test and UI changes with **Rebuild Solution** on `Debug x64` and **Run All Tests** in Test Explorer.

## 4. Accurate Documentation & Commit Reporting
- Record only observed build outputs, test counts (`16/16` passed on `Debug x64`), and verified file changes in logs, changelogs, and task trackers.
- Distinguish clearly between completed/verified items and pending manual/end-to-end checks.