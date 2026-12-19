@echo off
rem This file is saved as CP949. cmd misreads Korean in UTF-8 batch files.
chcp 949 >nul
title Mercury Deck 빌드
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET SDK를 찾을 수 없어요. .NET 9 SDK를 설치한 뒤 다시 실행하세요.
    pause
    exit /b 1
)

:wait
"%SystemRoot%\System32\tasklist.exe" /fi "imagename eq MercuryDeck.exe" 2>nul | "%SystemRoot%\System32\find.exe" /i "MercuryDeck.exe" >nul
if not errorlevel 1 (
    echo Mercury Deck이 실행 중이에요. 저장하고 종료한 뒤 아무 키나 누르세요.
    pause >nul
    goto wait
)

echo 빌드하는 중이에요...
dotnet publish Mercury.csproj -c Release -o output
set "result=%errorlevel%"
chcp 949 >nul
if not "%result%"=="0" (
    echo.
    echo 빌드하지 못했어요. 위의 오류 내용을 확인하세요.
    pause
    exit /b 1
)

echo.
echo 빌드를 마쳤어요. output\MercuryDeck.exe
set "answer="
set /p "answer=지금 실행할까요? (Y/N) "
if /i "%answer%"=="Y" start "" "output\MercuryDeck.exe"
