---
description: This project's own C# conventions, which its code reviews ask for, on top of the template's
applyTo: "**/*.cs"
---

# NCode.LiveCollections C# Conventions

These conventions are this project's own, for every `.cs` file. They add to the template's `.github/instructions/csharp.instructions.md` and, in test projects, `.github/instructions/csharp-tests.instructions.md`, which still apply, and win where they differ. NCode Review asks for each of them on this repository's changes, so a plan or change that follows them saves a review round.

## File Header

- A new C# file starts with exactly two lines, `// Copyright © NCode Group` and `// SPDX-License-Identifier: Apache-2.0`, then a blank line: the header `.editorconfig`'s `file_header_template` sets.
- An existing file keeps its header, also the `#region Copyright Preamble` block many files still start with: a change that edits a file leaves its header as it is and never rewrites it to the two lines.

## XML Documentation

- Every member a change adds, private members included, gets a `///` comment with a substantive `<summary>`, and a `<returns>` when it returns a value.
- Overloads don't repeat each other's documentation: each overload's `<summary>` says what sets it apart from the others.
- A documentation paragraph wraps at 120 columns.
- The documentation states every behavior the code has, such as what a member throws, when it signals a change and what it disposes.
