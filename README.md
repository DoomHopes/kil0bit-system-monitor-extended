# Kil0bit System Monitor — Extended Edition (v3.4.0)

<div align="center">

<img src="icon.png" width="100" height="100" alt="Kil0bit System Monitor" />

**Расширенная модификация легковесного системного оверлея для Windows 10/11.**  
Построена на C# (.NET 8), WPF, Win32 GDI+ и `LibreHardwareMonitorLib` (`PawnIO`).

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg?style=flat-square)](LICENSE)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-blueviolet?style=flat-square)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)

</div>

---

## О проекте (Русский)

Это расширенная версия [kil0bit-kb/kil0bit-system-monitor](https://github.com/kil0bit-kb/kil0bit-system-monitor) — ультралёгкого монитора ресурсов, который встраивается прямо в панель задач Windows (или работает в виде плавающего оверлея) с минимальной нагрузкой на систему.

### Что нового в Extended Edition (v3.4.0)

- **Мониторинг напряжений БП в реальном времени:**
  - Линии **`+12V`**, **`+5V`**, **`+3.3V`** и напряжение ядра процессора **`Vcore`** (`VCR`).
  - Встроенная интеграция с `LibreHardwareMonitorLib 0.9.6` через подписанный драйвер **PawnIO** (не вызывает ложных срабатываний Защитника Windows в отличие от устаревшего `WinRing0`).
  - Поддержка стандартных именованных датчиков материнских плат + калиброванный профиль делителей для плат **ASRock на чипе Nuvoton NCT6796D-R** (проверено на `ASRock H510M-HVS R2.0`).
- **Расширенная телеметрия CPU, GPU и охлаждения:**
  - **CPU:** температура (`CTM`), энергопотребление пакета в ваттах (`CPW`), частота в ГГц (`CLK`).
  - **GPU:** энергопотребление в ваттах (`GPW`), занятая видеопамять VRAM в ГБ (`VRM`), температура Hot Spot (`HOT`).
  - **Вентиляторы материнской платы:** обороты `FN1` / `FN2` (RPM).
- **Динамическая цветовая подсветка нагрузки (Warning / Critical):**
  - Автоматическая подсветка текста значения и тонкой рамки капсулы при повышенной нагрузке (**Warning**, по умолчанию `#FFB300`) и при упоре в максимум / перегреве / выходе БП за допуск ATX (**Critical**, по умолчанию `#FF5252`).
  - Полностью настраивается в **Settings → Appearance → Load Color Alerts** (можно отключить или выбрать свои цвета).
- **Живая панель датчиков в настройках:**
  - В разделе **Settings → Monitoring → Live PSU & Sensors** отображаются текущие показания БП, CPU, GPU, вентиляторов, модель материнской платы и статус драйвера.
- **Исправления и улучшения стабильности:**
  - **Фикс температуры NVIDIA GPU на русской и других неанглийских локалях Windows:** парсинг дробного вывода `nvidia-smi` переведён на `CultureInfo.InvariantCulture`.
  - **Исправлена привязка цветов секций:** цвета теперь привязаны к типу секции (`Net`, `CPU/RAM`, `GPU`, `PSU/Fans`, `Disk`), а не к порядковому номеру колонки.
  - **Автозапуск без окна UAC:** при включении *Run at Startup* создаётся задача в Планировщике задач Windows (`\Kil0bitSystemMonitor`, `RunLevel: Highest`), чтобы после перезагрузки оверлей сразу имел доступ к датчикам БП.

---

### Пороги цветовой индикации

| Параметр | Warning (жёлто-оранжевый) | Critical (красный) |
|---|---|---|
| **Диск `SPD` (активность)** | ≥ 80% | ≥ 95% |
| **Диск `CDK / DDK / EDK` (занятость)** | ≥ 85% | ≥ 95% |
| **CPU нагрузка (`CPU`)** | ≥ 80% | ≥ 95% |
| **RAM нагрузка (`RAM`)** | ≥ 80% | ≥ 92% |
| **CPU температура (`CTM`)** | ≥ 75 °C | ≥ 88 °C |
| **CPU мощность (`CPW`)** | ≥ 60 Вт | ≥ 85 Вт |
| **GPU нагрузка (`GPU`)** | ≥ 85% | ≥ 97% |
| **GPU температура (`TMP`)** | ≥ 75 °C | ≥ 85 °C |
| **GPU Hot Spot (`HOT`)** | ≥ 90 °C | ≥ 100 °C |
| **GPU мощность (`GPW`)** | ≥ 140 Вт | ≥ 162 Вт |
| **GPU VRAM (`VRM`)** | ≥ 80% объёма | ≥ 92% объёма |
| **БП `+12V` / `+5V` / `+3.3V`** | отклонение > ±3.5% | выход за допуск ATX (±5%) |
| **Сеть (`UP` / `DN`)** | ≥ 25 MB/s | ≥ 80 MB/s |
| **Вентиляторы (`FN1` / `FN2`)** | ≥ 2000 RPM | ≥ 2800 RPM |

---

### Требования

- **Windows 10 / 11 (x64)**
- **[.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)** (или .NET 8.0 SDK для сборки из исходников)
- **[PawnIO](https://github.com/namazso/PawnIO.Setup/releases)** — драйвер для чтения датчиков материнской платы (напряжения БП, температура/мощность CPU, вентиляторы). Без него оверлей продолжит работать через стандартные счётчики Windows и `nvidia-smi`.
- **Права администратора** (запрашиваются через `app.manifest` для доступа к `PawnIO`).

---

### Сборка из исходников

```powershell
# Клонирование репозитория
git clone https://github.com/DoomHopes/kil0bit-system-monitor-extended.git
cd kil0bit-system-monitor-extended

# Публикация Release-сборки (использует установленный .NET 8 Desktop Runtime)
dotnet publish Kil0bitSystemMonitor.csproj -c Release -r win-x64 --no-self-contained -o publish_custom
```

Готовые файлы появятся в папке `publish_custom/`. Для запуска выполните `Kil0bitSystemMonitor.exe` (или `Kil0bitSystemMonitor.exe --startup` для старта без открытия окна настроек).

---

### Архитектура расширений

- `Models/HardwareSensorSnapshot.cs` — неизменяемый снимок датчиков (`HardwareSensorSnapshot`), проверка допусков БП (`PsuVoltageGuard`) и оценщик порогов (`MetricThresholdEvaluator`).
- `Services/IHardwareSensorProvider.cs` — абстракция источника низкоуровневых датчиков.
- `Services/LibreHardwareSensorProvider.cs` — реализация на базе `LibreHardwareMonitorLib` + `PawnIO`.
- `Services/TelemetryService.cs` — объединение аппаратных датчиков, системных счётчиков Windows и `nvidia-smi` (с `InvariantCulture`).
- `Services/StartupService.cs` — регистрация автозапуска через Планировщик задач Windows с повышенными правами.
- `OverlayWindow.cs` — рендеринг Win32 GDI+ оверлея с капсулами и динамической подсветкой порогов.
- `SettingsWindow.xaml` / `SettingsWindow.xaml.cs` — окно настроек, тумблеры телеметрии, живая карточка датчиков и выбор цветов.

---

## Original Project & Credits

Based on **[kil0bit System Monitor](https://github.com/kil0bit-kb/kil0bit-system-monitor)** by **KB - kil0bit**, licensed under the [MIT License](LICENSE).

- Original Repository: [github.com/kil0bit-kb/kil0bit-system-monitor](https://github.com/kil0bit-kb/kil0bit-system-monitor)
- Hardware Sensors Library: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) & [PawnIO](https://github.com/namazso/PawnIO)
