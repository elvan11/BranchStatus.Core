## 1. Project Setup
- [x] 1.1 Configure a project-less .NET 10 entry point (top-level statements, optional global.json) that succeeds with `dotnet run`.
- [x] 1.2 Declare the RazorConsole.Core package dependency using the supported project-less package reference syntax.

## 2. Branch Data Gathering
- [x] 2.1 Ensure the app discovers the repository root from any subdirectory before running Git commands.
- [x] 2.2 Fetch `origin` to refresh branch metadata and capture branch names, last commit author, and commit timestamp.
- [x] 2.3 Sort remote branches by last commit timestamp descending.

## 3. Console UI
- [x] 3.1 Render a table with columns for Branch, Author, and Last Modified using RazorConsole.Core.
- [x] 3.2 Show only the 10 most recent branches initially and implement a RazorConsole "Show more..." control that appends the next 10 each time until all branches are displayed.
- [x] 3.3 Handle repositories with fewer than 10 remote branches gracefully without showing the button.

## 4. Developer Experience
- [x] 4.1 Document prerequisites (Git, .NET 10 SDK) and usage instructions.
- [x] 4.2 Add automated coverage (unit or integration) for the branch sorting and pagination logic.

