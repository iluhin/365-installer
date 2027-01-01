@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
if not exist dist mkdir dist
set "opt=/nologo /codepage:65001 /optimize+ /platform:anycpu /r:System.Xml.Linq.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll"
"%CSC%" %opt% /target:exe /out:dist\Tests.exe Tests.cs Office.cs Media.cs || exit /b 1
dist\Tests.exe || exit /b 1
"%CSC%" %opt% /target:winexe /out:dist\ILUHIN-365.exe /win32icon:assets\app.ico ^
 /res:assets\word.png,word.png /res:assets\excel.png,excel.png /res:assets\powerpoint.png,powerpoint.png ^
 /res:assets\outlook.png,outlook.png /res:assets\onenote.png,onenote.png /res:assets\access.png,access.png ^
 /res:assets\title.png,title.png /res:assets\darktext.png,darktext.png /res:assets\m365_48x1.png,m365_48x1.png ^
 Window.cs Office.cs Install.cs Progress.cs Panels.cs Media.cs Source.cs || exit /b 1
echo Built dist\ILUHIN-365.exe
