@echo off
setlocal
set "APP=%~dp0iRouteDemoControl\publish\iRouteDemoControl.exe"
if not exist "%APP%" (
  powershell.exe -NoProfile -WindowStyle Hidden -Command "Add-Type -AssemblyName PresentationFramework; [System.Windows.MessageBox]::Show('La aplicación no está publicada todavía. Consulte tools\\iRouteDemoControl\\README.md.', 'iRoute Demo Control')"
  exit /b 1
)
start "" "%APP%"
exit /b 0
