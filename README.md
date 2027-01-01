<p align="center">
  <strong>Русский</strong>　·　<a href="README.en.md">English</a>
</p>

![365 Installer — выборочная установка Microsoft 365 для Windows](docs/images/365-installer-ru.svg)

<p align="center">
  <a href="https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.exe"><img src="https://img.shields.io/badge/Скачать_EXE-v1.2.1-ffb627?style=for-the-badge&amp;labelColor=252529" alt="Скачать EXE версии 1.2.1"></a>
  <a href="https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.zip"><img src="https://img.shields.io/badge/ZIP-с_инструкцией-393942?style=for-the-badge&amp;labelColor=252529" alt="Скачать ZIP с инструкцией"></a>
</p>

<p align="center">
  <a href="https://github.com/iluhin/365-installer/releases/latest">Последний релиз</a>　·　<a href="docs/guide.ru.md">Руководство</a>　·　<a href="CHANGELOG.md">История версий</a>　·　<a href="https://github.com/iluhin/365-installer/issues/new/choose">Сообщить об ошибке</a>
</p>

**365 Installer** позволяет установить, например, только Word и Excel. Отметьте нужные приложения, и утилита создаст конфигурацию для официального Office Deployment Tool (ODT). После установки она сверит состав пакета с вашим выбором.

| Выбор приложений · RU | Источник установки · EN |
|:---:|:---:|
| [![Выбор Word, Excel и PowerPoint в тёмной теме](docs/images/apps-ru.png)](docs/images/apps-ru.png) | [![Ссылки Microsoft и выбор локального образа в светлой теме](docs/images/source-en.png)](docs/images/source-en.png) |

## Быстрый старт

Для работы нужны Windows 10 или 11 с .NET Framework 4.8, права администратора при установке и лицензия Microsoft 365 с настольными приложениями. Утилита портативная. Сам Office устанавливается в систему.

1. [Скачайте EXE](https://github.com/iluhin/365-installer/releases/download/v1.2.1/ILUHIN-365-1.2.1.exe) и отметьте нужные приложения из шести доступных — Word, Excel, PowerPoint, классический Outlook, OneNote и Access.
2. Укажите подписку, язык **Office** и разрядность. Переключатель **RU / EN** меняет только интерфейс утилиты. Сохраните XML, чтобы сверить выбор после обновления.
3. Сохраните документы, закройте Office и нажмите **Установить**. Для новой установки выберите источник из таблицы. Проверьте список приложений перед подтверждением.

| Вариант | Когда выбрать |
|---|---|
| **Через ODT** | Нужна актуальная сборка из текущего канала Microsoft. |
| **Скачать IMG** | Загрузка через ODT прерывается. Прямая загрузка образа с Microsoft CDN поддерживает паузу и докачку. Размер около 5 ГБ. |
| **Открыть IMG** | Уже есть официальный IMG или ISO нужной редакции и языка. Утилита подключит его для чтения. После установки сразу обновите Office. |

> [!WARNING]
> Если Office уже установлен, **Применить** может удалить неотмеченные приложения этого пакета. Проверьте выбор до подтверждения. Для изменения существующей установки сохраняются её языки и разрядность.

## Что происходит при обновлении Office

Для невыбранных приложений утилита задаёт `ExcludeApp`, а автообновления оставляет включёнными. Обычные обновления Click-to-Run используют сохранённую конфигурацию. Общие файлы могут загружаться даже для одного Word.

Онлайн-восстановление, смена редакции и политики организации могут изменить состав пакета. После обновления нажмите **Открыть XML** и выберите сохранённый профиль для сравнения. [Как проверить исключения и восстановить выбор](docs/guide.ru.md#как-проверить-после-обновления).

## Проверка загрузки

EXE утилиты не подписан. Сравните результат команды PowerShell с записью для того же файла в [SHA256SUMS.txt](https://github.com/iluhin/365-installer/releases/download/v1.2.1/SHA256SUMS.txt). Перед запуском самого ODT утилита проверяет его подпись Microsoft.

```powershell
Get-FileHash .\ILUHIN-365-1.2.1.exe -Algorithm SHA256
```

[Сборка и тесты](CONTRIBUTING.md) · [Безопасность](SECURITY.md) · [Документация Microsoft](https://learn.microsoft.com/ru-ru/microsoft-365-apps/deploy/office-deployment-tool-configuration-options)

---

© 2027 365 Installer • Разработка [@iluhin](https://iluh.in/) • [v1.2.1](https://github.com/iluhin/365-installer/releases/tag/v1.2.1)

Независимый проект. Microsoft 365, Office и значки приложений принадлежат Microsoft. Дистрибутив и лицензия Office в комплект не входят.
