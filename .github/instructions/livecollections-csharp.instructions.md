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

- Every member a change adds, private members included, gets a `///` comment with a substantive `<summary>`, and a `<returns>` when it returns a value. A `[Fact]` or `[Theory]` test method is the one exception: its `Member_WhenState_Expected` name documents it, so it takes none, while a test project's helper types and members get their comments like any other.
- Overloads don't repeat each other's documentation: each overload's `<summary>` says what sets it apart from the others.
- A documentation paragraph wraps at 120 columns.
- The documentation states every behavior the code has, such as what a member throws, when it signals a change and what it disposes.

## Synchronization

- Guard shared state with a `lock` statement on a `System.Threading.Lock` property, declared as the template's members rule says, such as `private Lock SyncObj { get; } = new();`. The compiler already lowers that `lock` statement to `Lock.EnterScope()`, so don't call `EnterScope()` by hand.

## Tests

- A test asserts an exact count, such as how many times a callback ran or how many items a change added, never "at least one".
- A test never calls `Assert.NotNull` on a value whose type isn't nullable: it can't fail.
- A test of a callback proves the callback ran, such as by counting its calls, so it fails when the callback is never called.
- A disposal test fails when a subscription or a timer leaks: after the dispose, it signals the source or advances the `FakeTimeProvider`, and asserts that no callback ran.
- A type whose documentation promises thread safety gets a test that calls it from many threads at once.
- A test that proves a callback ran on another thread keeps that thread alive until it compares, or records a marker set on that thread, and never compares `ManagedThreadId` alone: the runtime gives a new thread the ID of one that ended.
