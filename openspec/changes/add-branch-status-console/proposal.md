## Why
- Provide a one-command way to inspect remote branch activity from the current repository.
- Align with the request for a project-less .NET 10 console experience using RazorConsole.Core.
- Deliver an interactive console UI that surfaces author and recency information for collaboration.

## What Changes
- Add a project-less .NET 10 console entry point runnable with `dotnet run`.
- Integrate RazorConsole.Core to render branch metadata in a table showing branch, author, and last modified time.
- Implement pagination with a RazorConsole "Show more..." control that reveals additional remote branches in batches of 10.
- Detect the repository root of the invoking directory and refresh `origin` branch metadata before display.

## Impact
- Introduces a dependency on RazorConsole.Core from NuGet.
- Requires developers to have the .NET 10 SDK and Git CLI available locally.
- Adds a new console workflow without altering existing components.
