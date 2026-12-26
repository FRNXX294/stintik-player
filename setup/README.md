# Stintik Player — установщик

`StintikPlayer.iss` — сценарий [Inno Setup](https://jrsoftware.org/isinfo.php) (проверено на 7.1.1).
Собирает один файл `dist\StintikPlayerSetup.exe`, который можно переслать другу.

## Что делает установщик

- устанавливает самодостаточное приложение `StintikPlayer.exe` (~72 МБ, .NET и NAudio внутри)
  в `%LOCALAPPDATA%\Programs\Stintik Player` — **без прав администратора**;
- создаёт ярлык в меню «Пуск» и (по умолчанию) на рабочем столе;
- предлагает запустить Stintik Player после установки;
- регистрирует деинсталлятор в «Установка и удаление программ» / «Приложения» Windows;
- настройки пользователя в `%APPDATA%\StintikPlayer` при удалении не трогаются.

Системные требования: Windows 10 2004+ (build 19041) или Windows 11, x64.

## Сборка

1. Соберите приложение (если ещё не собрано):
   ```
   dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist
   ```
   (это делает из корня проекта `setup\build.ps1`, если `..\dist\StintikPlayer.exe` отсутствует).
2. Установите Inno Setup 7.1.1 (или 6.3+) и выполните:
   ```
   powershell -NoProfile -ExecutionPolicy Bypass -File setup\build.ps1
   ```
   либо напрямую: `ISCC.exe setup\StintikPlayer.iss`.
3. Готовый установщик: `setup\dist\StintikPlayerSetup.exe`.

Тихая установка для проверки:
```
StintikPlayerSetup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="C:\Temp\StintikPlayerTest"
```
(ключ `/NOICONS` — не создавать ярлыки; `/TASKS=""` — без значка на рабочем столе).
Удаление: `unins000.exe /VERYSILENT` в папке установки или через «Приложения» Windows.
