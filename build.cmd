@echo off
rem Builds SnipTool.exe with the .NET Framework compiler that ships with Windows (no SDK needed).
rem   build.cmd              compile
rem   node make-icon.js      (re)generate SnipTool.ico first, if you change the icon design
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

rem /win32icon       = the icon Explorer, the taskbar and Alt+Tab show for the exe
rem /resource        = the same icon embedded so the app's windows can load crisp 16/48 px versions
"%CSC%" /nologo /target:winexe /optimize+ ^
  /win32icon:SnipTool.ico /resource:SnipTool.ico,SnipTool.ico ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  /out:SnipTool.exe SnipTool.cs
if errorlevel 1 exit /b 1
echo Built SnipTool.exe
