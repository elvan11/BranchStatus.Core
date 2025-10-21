# BranchStatus.Core

Project-less .NET 10 console utility that surfaces the latest activity for remote Git branches using RazorConsole.Core.

## Prerequisites
- Git CLI available on the `PATH`.
- .NET 10.0 SDK (RC2 or newer). The included `global.json` pins the expected preview build.

## Usage
```bash
# Inspect the most recent remote branches from the current repository
dotnet run BranchStatus.cs
```

The app automatically fetches `origin`, sorts remote branches by their last commit time, and renders the results as a paged RazorConsole table. Use the `Show more…` button to reveal additional branches in batches of 10.

## Self-Tests
```bash
# Run the built-in diagnostics for sorting and pagination logic
dotnet run BranchStatus.cs -- --self-test
```
