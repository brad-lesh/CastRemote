$ErrorActionPreference = "Stop"
dotnet test CastDeskRemote.slnx -c Release
dotnet publish src/CastDeskRemote/CastDeskRemote.csproj `
    -c Release `
    -f net10.0-windows10.0.19041.0 `
    -r win-x64 `
    --self-contained true `
    -o dist `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true
Write-Host "Built dist/CastDeskRemote.exe"
