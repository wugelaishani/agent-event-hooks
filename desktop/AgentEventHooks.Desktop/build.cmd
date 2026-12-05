@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo .NET Framework C# compiler was not found at "%CSC%".
  exit /b 1
)
if not exist "bin\Release" mkdir "bin\Release"
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:"bin\Release\AgentEventHooks.Desktop.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll Program.cs Models.cs NodeBridge.cs MainForm.cs
if errorlevel 1 exit /b %errorlevel%
echo Built bin\Release\AgentEventHooks.Desktop.exe
