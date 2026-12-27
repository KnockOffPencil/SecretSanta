---
description: C# coding standards for SecretSanta Desktop.
applyTo: "**/*.cs"
---

# SecretSanta Desktop - C# Instructions

## Naming Conventions

- Use PascalCase for classes, interfaces, properties, and methods.
- Prefix interfaces with `I` (e.g., `ISecretSantaService`).
- Use camelCase for local variables and parameters.
- Use _camelCase for private fields.
- Suffix asynchronous methods with `Async`.
- Use meaningful, descriptive names.

## Code Style

- Use 2-space indentation and keep lines under 120 characters.
- Always use braces, placing opening braces on the same line.
- Use explicit access modifiers.
- Organize class members: fields, properties, constructors, public methods, private methods.
- Use `var` when the type is obvious.
- Prefer modern C# syntax when it improves readability.
- Keep using directives organized and remove unused imports.

## Code Organization

- Keep methods short, focused, and easy to understand.
- Avoid unnecessary nesting, duplication, and complexity.
- Prefer composition over inheritance when appropriate.
- Separate UI logic, business logic, and data access.
- Reuse existing functionality before introducing new abstractions.
- Use dependency injection when beneficial.

## Best Practices

- Prioritize readability and maintainability over clever solutions.
- Use named constants instead of unexplained magic numbers.
- Handle exceptions appropriately with meaningful error messages.
- Document complex logic and public APIs when necessary.
- Write unit tests for critical functionality.
- Follow existing project patterns and conventions.

## Asynchronous Programming

- Use async/await for I/O-bound operations.
- Return Task or Task; use async void only for event handlers.
- Avoid blocking calls such as .Result and .Wait().
- Support cancellation for long-running operations.
- Use Task.WhenAll for independent concurrent operations when appropriate.
- Keep UI operations responsive.
- Use ConfigureAwait(false) in library code when appropriate.

## Copilot Behavior

- Examine existing code before suggesting changes.
- Prefer simple solutions over unnecessary abstractions.
- Explain why significant changes are necessary.
- Identify the exact files being modified.
- Avoid changing unrelated functionality.
- Do not introduce new packages without justification.
- Preserve existing architecture unless a change is approved.
- When multiple approaches exist, recommend the simplest maintainable option.
