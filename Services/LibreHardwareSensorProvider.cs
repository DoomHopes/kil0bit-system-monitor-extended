using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using Kil0bitSystemMonitor.Models;
using LibreHardwareMonitor.Hardware;

namespace Kil0bitSystemMonitor.Services
{
    /// <summary>
    /// Реализация провайдера аппаратных датчиков на базе LibreHardwareMonitorLib (PawnIO).
    /// Поддерживает стандартные именованные линии БП и калиброванный профиль ASRock NCT6796D-R.
    /// </summary>
    public sealed class LibreHardwareSensorProvider : IHardwareSensorProvider
    {
        private readonly object _syncRoot = new();
        private Computer? _computer;
        private bool _disposed;

        public bool IsAvailable { get; private set; }
        public string StatusMessage { get; private set; } = "Initializing...";

        public LibreHardwareSensorProvider()
        {
            Initialize();
        }

        private void Initialize()
        {
            lock (_syncRoot)
            {
                try
                {
                    bool isAdmin = IsRunningAsAdministrator();
                    var computer = new Computer
                    {
                        IsCpuEnabled = true,
                        IsGpuEnabled = true,
                        IsMotherboardEnabled = true,
                        IsControllerEnabled = true,
                        IsPsuEnabled = true,
                        IsMemoryEnabled = false,
                        IsNetworkEnabled = false,
                        IsStorageEnabled = false
                    };

                    computer.Open();
                    _computer = computer;
                    IsAvailable = true;
                    StatusMessage = isAdmin
                        ? "LibreHardwareMonitor active (Admin / PawnIO)"
                        : "LibreHardwareMonitor active (Limited: run as Admin for PSU/CPU)";
                }
                catch (Exception ex)
                {
                    IsAvailable = false;
                    StatusMessage = $"Hardware sensors unavailable: {ex.Message}";
                }
            }
        }

        public HardwareSensorSnapshot ReadSnapshot()
        {
            lock (_syncRoot)
            {
                if (_disposed || !IsAvailable || _computer == null)
                {
                    return HardwareSensorSnapshot.Empty(StatusMessage);
                }

                try
                {
                    string motherboardName = "";
                    float? v12 = null, v5 = null, v33 = null, vcore = null;
                    float? cpuTemp = null, cpuPower = null, cpuClock = null;
                    float? gpuUsage = null, gpuTemp = null, gpuHotSpot = null, gpuPower = null;
                    float? gpuVramUsed = null, gpuVramTotal = null, gpuVoltage = null, gpuClock = null, gpuFan = null;
                    var activeFans = new List<float>();

                    foreach (IHardware hardware in _computer.Hardware)
                    {
                        try
                        {
                            hardware.Update();

                            switch (hardware.HardwareType)
                            {
                                case HardwareType.Motherboard:
                                    motherboardName = hardware.Name ?? "";
                                    ReadMotherboardSensors(hardware, motherboardName, ref v12, ref v5, ref v33, ref vcore, activeFans);
                                    break;

                                case HardwareType.Psu:
                                    ReadPsuSensors(hardware, ref v12, ref v5, ref v33);
                                    break;

                                case HardwareType.Cpu:
                                    ReadCpuSensors(hardware, ref cpuTemp, ref cpuPower, ref cpuClock, ref vcore);
                                    break;

                                case HardwareType.GpuNvidia:
                                case HardwareType.GpuAmd:
                                case HardwareType.GpuIntel:
                                    // Приоритет отдаём дискретной видеокарте, если их несколько
                                    if (!gpuTemp.HasValue || hardware.HardwareType == HardwareType.GpuNvidia || hardware.HardwareType == HardwareType.GpuAmd)
                                    {
                                        ReadGpuSensors(hardware, ref gpuUsage, ref gpuTemp, ref gpuHotSpot, ref gpuPower,
                                            ref gpuVramUsed, ref gpuVramTotal, ref gpuVoltage, ref gpuClock, ref gpuFan);
                                    }
                                    break;
                            }
                        }
                        catch
                        {
                            // Игнорируем ошибку отдельного узла, чтобы остальные датчики продолжали обновляться
                        }
                    }

                    return new HardwareSensorSnapshot
                    {
                        IsAvailable = true,
                        StatusMessage = StatusMessage,
                        MotherboardName = motherboardName,
                        Voltage12V = SanitizePositive(v12, 1f, 20f),
                        Voltage5V = SanitizePositive(v5, 1f, 10f),
                        Voltage33V = SanitizePositive(v33, 1f, 6f),
                        CpuVcore = SanitizePositive(vcore, 0.2f, 2.5f),
                        CpuTemperature = SanitizePositive(cpuTemp, 1f, 130f),
                        CpuPowerWatts = SanitizeNonNegative(cpuPower, 500f),
                        CpuClockMhz = SanitizePositive(cpuClock, 100f, 10000f),
                        GpuUsagePercent = SanitizeNonNegative(gpuUsage, 100f),
                        GpuTemperature = SanitizePositive(gpuTemp, 1f, 130f),
                        GpuHotSpotTemperature = SanitizePositive(gpuHotSpot, 1f, 140f),
                        GpuPowerWatts = SanitizeNonNegative(gpuPower, 1000f),
                        GpuVramUsedMb = SanitizeNonNegative(gpuVramUsed, 262144f),
                        GpuVramTotalMb = SanitizePositive(gpuVramTotal, 128f, 262144f),
                        GpuCoreVoltage = SanitizePositive(gpuVoltage, 0.2f, 2.5f),
                        GpuCoreClockMhz = SanitizePositive(gpuClock, 50f, 6000f),
                        GpuFanPercent = SanitizeNonNegative(gpuFan, 100f),
                        Fan1Rpm = activeFans.Count > 0 ? activeFans[0] : null,
                        Fan2Rpm = activeFans.Count > 1 ? activeFans[1] : null
                    };
                }
                catch (Exception ex)
                {
                    return HardwareSensorSnapshot.Empty($"Read error: {ex.Message}");
                }
            }
        }

        private static void ReadMotherboardSensors(
            IHardware motherboard,
            string boardName,
            ref float? v12,
            ref float? v5,
            ref float? v33,
            ref float? vcore,
            List<float> activeFans)
        {
            foreach (IHardware sub in motherboard.SubHardware)
            {
                try
                {
                    sub.Update();
                }
                catch
                {
                    continue;
                }

                float? rawVoltage2 = null;
                float? rawVoltage5 = null;
                float? fallback33V = null;
                float? boardVcore = null;
                bool isAsrockNuvoton = boardName.Contains("ASRock", StringComparison.OrdinalIgnoreCase) &&
                                       (sub.Name?.Contains("NCT679", StringComparison.OrdinalIgnoreCase) ?? false);

                foreach (ISensor sensor in sub.Sensors)
                {
                    if (!IsValidNumber(sensor.Value)) continue;
                    float val = sensor.Value!.Value;
                    string name = sensor.Name ?? "";

                    if (sensor.SensorType == SensorType.Voltage)
                    {
                        if (name.Equals("+12V", StringComparison.OrdinalIgnoreCase))
                        {
                            v12 = val;
                        }
                        else if (name.Equals("+5V", StringComparison.OrdinalIgnoreCase))
                        {
                            v5 = val;
                        }
                        else if (name.Equals("+3.3V", StringComparison.OrdinalIgnoreCase) ||
                                 name.Equals("+3.3V (3VCC)", StringComparison.OrdinalIgnoreCase))
                        {
                            v33 = val;
                        }
                        else if (name.Equals("AVCC", StringComparison.OrdinalIgnoreCase) && !fallback33V.HasValue)
                        {
                            fallback33V = val;
                        }
                        else if (name.Equals("Vcore", StringComparison.OrdinalIgnoreCase) && val > 0.3f && val < 1.8f)
                        {
                            boardVcore = val;
                        }
                        else if (name.Equals("Voltage #2", StringComparison.OrdinalIgnoreCase))
                        {
                            rawVoltage2 = val;
                        }
                        else if (name.Equals("Voltage #5", StringComparison.OrdinalIgnoreCase))
                        {
                            rawVoltage5 = val;
                        }
                    }
                    else if (sensor.SensorType == SensorType.Fan && val > 50f && val < 15000f)
                    {
                        activeFans.Add(val);
                    }
                }

                // Калиброванный профиль делителей для ASRock на Nuvoton NCT6796D-R (например, H510M-HVS R2.0):
                // in4 (Voltage #5) -> линия +12V (делитель 12:1), in1 (Voltage #2) -> линия +5V (делитель 5:1).
                if (isAsrockNuvoton)
                {
                    if (!v12.HasValue && rawVoltage5.HasValue && rawVoltage5.Value is >= 0.85f and <= 1.15f)
                    {
                        v12 = rawVoltage5.Value * 12.0f;
                    }
                    if (!v5.HasValue && rawVoltage2.HasValue && rawVoltage2.Value is >= 0.85f and <= 1.15f)
                    {
                        v5 = rawVoltage2.Value * 5.0f;
                    }
                }

                if (!v33.HasValue && fallback33V.HasValue)
                {
                    v33 = fallback33V;
                }

                if (!vcore.HasValue && boardVcore.HasValue)
                {
                    vcore = boardVcore;
                }
            }
        }

        private static void ReadPsuSensors(IHardware psu, ref float? v12, ref float? v5, ref float? v33)
        {
            foreach (ISensor sensor in psu.Sensors)
            {
                if (sensor.SensorType != SensorType.Voltage || !IsValidNumber(sensor.Value)) continue;
                string name = sensor.Name ?? "";
                if (name.Contains("12V", StringComparison.OrdinalIgnoreCase)) v12 = sensor.Value;
                else if (name.Contains("5V", StringComparison.OrdinalIgnoreCase) && !name.Contains("SB", StringComparison.OrdinalIgnoreCase)) v5 = sensor.Value;
                else if (name.Contains("3.3V", StringComparison.OrdinalIgnoreCase)) v33 = sensor.Value;
            }
        }

        private static void ReadCpuSensors(
            IHardware cpu,
            ref float? cpuTemp,
            ref float? cpuPower,
            ref float? cpuClock,
            ref float? vcore)
        {
            float? coreMaxTemp = null;
            float? coreAvgTemp = null;
            float maxClock = 0f;

            foreach (ISensor sensor in cpu.Sensors)
            {
                if (!IsValidNumber(sensor.Value)) continue;
                float val = sensor.Value!.Value;
                string name = sensor.Name ?? "";

                switch (sensor.SensorType)
                {
                    case SensorType.Temperature:
                        if (name.Equals("CPU Package", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
                        {
                            cpuTemp = val;
                        }
                        else if (name.Equals("Core Max", StringComparison.OrdinalIgnoreCase))
                        {
                            coreMaxTemp = val;
                        }
                        else if (name.Equals("Core Average", StringComparison.OrdinalIgnoreCase))
                        {
                            coreAvgTemp = val;
                        }
                        break;

                    case SensorType.Power:
                        if (name.Equals("CPU Package", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("Package", StringComparison.OrdinalIgnoreCase))
                        {
                            cpuPower = val;
                        }
                        break;

                    case SensorType.Clock:
                        if (name.Contains("Core", StringComparison.OrdinalIgnoreCase) && val > maxClock)
                        {
                            maxClock = val;
                        }
                        break;

                    case SensorType.Voltage:
                        if (name.Equals("CPU Core", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("Core (SVI2 TFN)", StringComparison.OrdinalIgnoreCase))
                        {
                            vcore = val;
                        }
                        break;
                }
            }

            if (!cpuTemp.HasValue)
            {
                cpuTemp = coreMaxTemp ?? coreAvgTemp;
            }
            if (maxClock > 0f)
            {
                cpuClock = maxClock;
            }
        }

        private static void ReadGpuSensors(
            IHardware gpu,
            ref float? gpuUsage,
            ref float? gpuTemp,
            ref float? gpuHotSpot,
            ref float? gpuPower,
            ref float? vramUsed,
            ref float? vramTotal,
            ref float? gpuVoltage,
            ref float? gpuClock,
            ref float? gpuFan)
        {
            foreach (ISensor sensor in gpu.Sensors)
            {
                if (!IsValidNumber(sensor.Value)) continue;
                float val = sensor.Value!.Value;
                string name = sensor.Name ?? "";

                switch (sensor.SensorType)
                {
                    case SensorType.Load:
                        if (name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                            gpuUsage = val;
                        break;

                    case SensorType.Temperature:
                        if (name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                            gpuTemp = val;
                        else if (name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase))
                            gpuHotSpot = val;
                        break;

                    case SensorType.Power:
                        if (name.Equals("GPU Package", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Power", StringComparison.OrdinalIgnoreCase))
                        {
                            gpuPower ??= val;
                            if (name.Equals("GPU Package", StringComparison.OrdinalIgnoreCase)) gpuPower = val;
                        }
                        break;

                    case SensorType.SmallData:
                        if (name.Equals("GPU Memory Used", StringComparison.OrdinalIgnoreCase))
                            vramUsed = val;
                        else if (name.Equals("GPU Memory Total", StringComparison.OrdinalIgnoreCase))
                            vramTotal = val;
                        break;

                    case SensorType.Voltage:
                        if (name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                            gpuVoltage = val;
                        break;

                    case SensorType.Clock:
                        if (name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                            gpuClock = val;
                        break;

                    case SensorType.Control:
                        if (name.Contains("Fan", StringComparison.OrdinalIgnoreCase) && (!gpuFan.HasValue || val > gpuFan.Value))
                            gpuFan = val;
                        break;
                }
            }
        }

        private static bool IsValidNumber(float? value) =>
            value.HasValue && !float.IsNaN(value.Value) && !float.IsInfinity(value.Value);

        private static float? SanitizePositive(float? value, float min, float max) =>
            IsValidNumber(value) && value!.Value >= min && value.Value <= max ? value.Value : null;

        private static float? SanitizeNonNegative(float? value, float max) =>
            IsValidNumber(value) && value!.Value >= 0f && value.Value <= max ? value.Value : null;

        private static bool IsRunningAsAdministrator()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            lock (_syncRoot)
            {
                if (_disposed) return;
                _disposed = true;
                try { _computer?.Close(); } catch { }
                _computer = null;
                IsAvailable = false;
            }
        }
    }
}
