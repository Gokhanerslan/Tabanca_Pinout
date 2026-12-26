@echo off
rem Tabanca.exe programini kaynak koddan (Tabanca.cs) derler.
rem Windows'ta hazir gelen derleyiciyi kullanir, bir sey kurmak gerekmez.
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "CIKTI=%~1"
if "%CIKTI%"=="" set "CIKTI=..\Fiam\Tabanca.exe"
pushd "%~dp0"
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /win32icon:..\Fiam\logo.ico /r:System.Web.Extensions.dll /r:System.IO.Compression.dll "/out:%CIKTI%" Tabanca.cs
set SONUC=%ERRORLEVEL%
popd
exit /b %SONUC%
