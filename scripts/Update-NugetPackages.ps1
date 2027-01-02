Push-Location "$PSScriptRoot/.."
dotnet tool restore
dotnet outdated --upgrade:prompt --older-than 3
