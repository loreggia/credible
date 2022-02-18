[CmdletBinding()]
param (
  [Parameter()]
  [string]
  $Name,

  [Parameter()]
  [Switch]
  $NoBuild
)

$StartupProjectDir = "$PSScriptRoot/../src/Credible.Server";

if ("$Name" -eq "") {
  $Name = Read-Host -Prompt "Enter migration name";
}

& dotnet tool update dotnet-ef -g

if ($NoBuild -ne $true) {
  Write-Output "Building...";
  & dotnet build $StartupProjectDir -nologo -consoleLoggerParameters:NoSummary -verbosity:quiet
}

# Sqlite context
Write-Output "Adding sqlite migration";
$Env:Credible__Database__Provider = "Sqlite";
$Env:Credible__Database__ConnectionString = "Data Source=./data/ApplicationDbContext.db";
& dotnet ef migrations add "$Name" --project "$StartupProjectDir" --context "SqliteDbContext" --output-dir "Migrations/Sqlite" --no-build

# SqlServer context
Write-Output "Adding sql server migration";
$Env:Credible__Database__Provider = "SqlServer";
$Env:Credible__Database__ConnectionString = "Server=localhost;Database=credible;";
& dotnet ef migrations add "$Name" --project "$StartupProjectDir" --context "SqlServerDbContext" --output-dir "Migrations/SqlServer" --no-build

# PostgreSql context
Write-Output "Adding postgres migration";
$Env:Credible__Database__Provider = "PostgreSql";
$Env:Credible__Database__ConnectionString = "Host=localhost;Database=credible;";
& dotnet ef migrations add "$Name" --project "$StartupProjectDir" --context "PostgreSqlDbContext" --output-dir "Migrations/PostgreSql" --no-build
