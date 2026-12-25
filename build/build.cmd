@echo off
rem 用 Windows 自带 .NET Framework 编译器构建（无需安装任何 SDK）
rem 产物：PclFixTool.exe（命令行版）+ PclFixGui.exe（图形界面版）
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo 未找到 csc.exe，需要安装 .NET Framework 4.x
    exit /b 1
)

echo [1/2] 构建命令行版 PclFixTool.exe ...
"%CSC%" /nologo /target:exe /platform:anycpu /optimize+ /out:PclFixTool.exe src\PclFixCore.cs src\PclFixCli.cs
if errorlevel 1 exit /b 1

echo [2/2] 构建图形界面版 PclFixGui.exe ...
if exist app-icon.ico (
    "%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32icon:app-icon.ico /out:PclFixGui.exe src\PclFixCore.cs src\PclFixGui.cs
) else (
    "%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:PclFixGui.exe src\PclFixCore.cs src\PclFixGui.cs
)
if errorlevel 1 exit /b 1

echo.
echo 构建完成：
echo   PclFixTool.exe  （命令行版）
echo   PclFixGui.exe   （图形界面版）
