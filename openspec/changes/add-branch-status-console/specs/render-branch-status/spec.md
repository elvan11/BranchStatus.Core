## ADDED Requirements
### Requirement: Render Branch Status Table
The system MUST provide a project-less .NET 10 console command that surfaces remote branch activity from the `origin` remote using RazorConsole.Core.

#### Scenario: Project-less execution
- **GIVEN** the command is invoked with `dotnet run` targeting the .NET 10 SDK
- **WHEN** the application executes
- **THEN** it MUST succeed without relying on a `.csproj` file by declaring its dependencies inline.

#### Scenario: Repository discovery and remote refresh
- **GIVEN** the command executes within any directory inside a Git repository that has an `origin` remote
- **WHEN** the application starts
- **THEN** it MUST resolve the repository root directory
- **AND** it MUST refresh remote metadata by fetching from `origin` before reading branch details.

#### Scenario: Default table rendering
- **GIVEN** the command runs in a repository that has remote branches under `origin`
- **WHEN** the table is first rendered
- **THEN** it MUST list the 10 most recently modified remote branches in descending order of last commit timestamp
- **AND** each row MUST show the branch name, the last commit author, and the last commit timestamp
- **AND** the table MUST be rendered using RazorConsole.Core components.

#### Scenario: Show more pagination
- **GIVEN** more than 10 remote branches exist under `origin`
- **WHEN** the table renders
- **THEN** it MUST display a RazorConsole control labeled "Show more..."
- **AND** when the control is activated it MUST append the next 10 branches in the same order
- **AND** the control MUST remain available until all remote branches have been displayed, after which it MUST disappear.

#### Scenario: Limited branch count
- **GIVEN** at most 10 remote branches exist under `origin`
- **WHEN** the table renders
- **THEN** it MUST display every branch in the table
- **AND** it MUST omit the "Show more..." control.
