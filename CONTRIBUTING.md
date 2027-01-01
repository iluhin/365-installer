# Сборка и проверка · Build and test

[Русский](README.md) · [English](README.en.md)

## Windows

[![Windows build](https://github.com/iluhin/365-installer/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/iluhin/365-installer/actions/workflows/windows.yml)

GitHub Actions запускает тесты конфигурации, собирает EXE и проверяет его название на Windows Server 2022. Установка Office в этот процесс не входит.

GitHub Actions runs configuration tests, builds the EXE and checks its product name on Windows Server 2022. This job does not install Office.

В корне репозитория запустите команду в **cmd.exe** на Windows с .NET Framework 4.8. Скрипт использует системный компилятор C#, запускает проверки и собирает `dist\ILUHIN-365.exe`.

Run this command in **cmd.exe** from the project root on Windows with .NET Framework 4.8. It uses the framework C# compiler, runs the checks and builds `dist\ILUHIN-365.exe`.

```bat
build.cmd
```

## Интерфейс · UI tests

Дополнительная проверка отрисовки перемещает курсор. Используйте отдельный рабочий стол. Тест моделирует наличие Office и не запускает установку.

The optional repaint test moves the pointer. Use an idle test desktop. It simulates an installed suite and never starts Office setup.

```bat
"%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /codepage:65001 /out:dist\HoverTests.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll HoverTests.cs
cd dist
HoverTests.exe
```

## Изменения · Changes

- Опишите проблему, ожидаемое поведение и результат проверки. Для изменений интерфейса приложите скриншоты RU и EN в обеих темах. Удалите персональные данные.
- При изменении XML проверьте новую и существующую установки, x86 и x64, а также сохранение исключений. Не включайте образы Office, журналы или собранные EXE в коммиты.
- Describe the problem, expected behavior and tests. Include redacted RU and EN screenshots for both themes when changing the UI.
- For XML changes, test new and existing installations, x86 and x64 and the resulting exclusions. Keep Office images, logs and compiled EXEs out of commits.

Реальные установка и обновление проверяются отдельно на лицензированной тестовой системе Windows. Инструкция приведена в [руководстве](docs/guide.ru.md#как-проверить-после-обновления).

Verify real installation and update behavior separately on a licensed Windows test system using the [guide](docs/guide.en.md#check-after-an-update).
