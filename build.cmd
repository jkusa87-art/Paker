@echo off
rem Wymaga .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
rem oraz NSIS 3 (do instalatora): https://nsis.sourceforge.io
dotnet publish Paker\Paker.csproj -c Release -o publish -p:PublishSingleFile=false -p:PublishReadyToRun=true
makensis /DSRCDIR=..\publish installer\paker.nsi
rem Wersja przenośna – jeden plik:
dotnet publish Paker\Paker.csproj -c Release -o dist-portable
pause
