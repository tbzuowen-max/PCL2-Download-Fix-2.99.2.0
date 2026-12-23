@echo off
rem 用 Windows 自带 .NET Framework 编译器构建 PclFixTool.exe（无需安装任何 SDK）
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo 未找到 csc.exe，需要安装 .NET Framework 4.x
    exit /b 1
)
"%CSC%" /nologo /target:exe /platform:anycpu /optimize+ src\PclFixTool.cs
if errorlevel 1 exit /b 1
echo 构建完成：PclFixTool.exe
