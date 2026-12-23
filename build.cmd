@echo off
cd /d "%~dp0"
dotnet publish RemnantPriceCheck.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "..\Distribution\EXE" || exit /b 1
dotnet publish RemnantPriceCheck.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:Portable=true -o "..\Distribution\Portable" || exit /b 1
